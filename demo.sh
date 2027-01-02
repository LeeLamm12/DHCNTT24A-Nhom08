#!/usr/bin/env bash
set -u

BASE_URL="${BASE_URL:-http://localhost:8080}"
ENV_FILE="${ENV_FILE:-.env}"
BODY_FILE="$(mktemp)"
PASS_COUNT=0
FAIL_COUNT=0
CREATED_TICKET_ID=""
TICKET_NEEDS_CLEANUP=0

ADMIN_TOKEN=""
TECH_TOKEN=""
LECTURER_TOKEN=""
STUDENT_TOKEN=""

cleanup() {
  if [ "$TICKET_NEEDS_CLEANUP" -eq 1 ] && [ -n "$CREATED_TICKET_ID" ]; then
    if [ -n "$TECH_TOKEN" ]; then
      curl -sS -o /dev/null -X PATCH \
        -H "Authorization: Bearer $TECH_TOKEN" \
        -H "Content-Type: application/json" \
        --data-binary '{"status":3,"note":"Dọn dẹp phiếu demo tự động"}' \
        "$BASE_URL/api/tickets/$CREATED_TICKET_ID/status" || true
    fi
    if [ -n "$STUDENT_TOKEN" ]; then
      curl -sS -o /dev/null -X PATCH \
        -H "Authorization: Bearer $STUDENT_TOKEN" \
        -H "Content-Type: application/json" \
        --data-binary '{"status":4}' \
        "$BASE_URL/api/tickets/$CREATED_TICKET_ID/status" || true
    fi
  fi
  rm -f "$BODY_FILE"
}
trap cleanup EXIT

trim_cr() {
  printf '%s' "${1%$'\r'}"
}

strip_quotes() {
  local val="$1"
  if [[ "$val" == \"*\" && "$val" == *\" && ${#val} -ge 2 ]]; then
    val="${val#\"}"
    val="${val%\"}"
  elif [[ "$val" == \'*\' && "$val" == *\' && ${#val} -ge 2 ]]; then
    val="${val#\'}"
    val="${val%\'}"
  fi
  printf '%s' "$val"
}

load_env_file() {
  local file="$1"
  if [ ! -f "$file" ]; then
    echo "Lỗi: không tìm thấy file '$file'. Hãy tạo .env từ .env.example trước." >&2
    exit 1
  fi

  local line key val
  while IFS= read -r line || [ -n "$line" ]; do
    line="$(trim_cr "$line")"
    [[ -z "$line" || "$line" == \#* ]] && continue
    [[ "$line" != *=* ]] && continue

    key="${line%%=*}"
    val="${line#*=}"
    key="${key#"${key%%[![:space:]]*}"}"
    key="${key%"${key##*[![:space:]]}"}"
    val="$(strip_quotes "$val")"

    case "$key" in
      SEED_ADMIN_EMAIL) SEED_ADMIN_EMAIL="$val" ;;
      SEED_ADMIN_PASSWORD) SEED_ADMIN_PASSWORD="$val" ;;
      SEED_TECHNICIAN_EMAIL) SEED_TECHNICIAN_EMAIL="$val" ;;
      SEED_TECHNICIAN_PASSWORD) SEED_TECHNICIAN_PASSWORD="$val" ;;
      SEED_LECTURER_EMAIL) SEED_LECTURER_EMAIL="$val" ;;
      SEED_LECTURER_PASSWORD) SEED_LECTURER_PASSWORD="$val" ;;
      SEED_STUDENT_EMAIL) SEED_STUDENT_EMAIL="$val" ;;
      SEED_STUDENT_PASSWORD) SEED_STUDENT_PASSWORD="$val" ;;
    esac
  done < "$file"
}

json_escape() {
  local s="$1"
  s="${s//\\/\\\\}"
  s="${s//\"/\\\"}"
  s="${s//$'\t'/\\t}"
  s="${s//$'\r'/\\r}"
  s="${s//$'\n'/\\n}"
  printf '%s' "$s"
}

extract_json_string() {
  local json="$1"
  local key="$2"
  printf '%s' "$json" | sed -n "s/.*\"${key}\"[[:space:]]*:[[:space:]]*\"\([^\"]*\)\".*/\1/p" | head -n 1
}

check_status() {
  local title="$1"
  local expected="$2"
  local actual="$3"

  if [ "$actual" = "$expected" ]; then
    echo "  [ĐẠT] $title | Mong đợi: $expected | Thực tế: $actual"
    PASS_COUNT=$((PASS_COUNT + 1))
    return 0
  else
    echo "  [LỖI] $title | Mong đợi: $expected | Thực tế: $actual"
    FAIL_COUNT=$((FAIL_COUNT + 1))
    return 1
  fi
}

http_call() {
  local method="$1"
  local url="$2"
  local token="${3:-}"
  local body="${4:-}"

  local args=(-sS -o "$BODY_FILE" -w "%{http_code}" -X "$method")
  if [ -n "$token" ]; then
    args+=(-H "Authorization: Bearer $token")
  fi

  if [ -n "$body" ]; then
    args+=(-H "Content-Type: application/json" --data-binary @-)
    printf '%s' "$body" | curl "${args[@]}" "$url"
  else
    curl "${args[@]}" "$url"
  fi
}

login_role() {
  local label="$1"
  local email="$2"
  local password="$3"
  local payload code token

  payload="{\"email\":\"$(json_escape "$email")\",\"password\":\"$(json_escape "$password")\"}"
  code="$(http_call POST "$BASE_URL/api/auth/login" "" "$payload")"
  check_status "Đăng nhập $label" "200" "$code" || {
    LAST_TOKEN=""
    return 1
  }

  token="$(extract_json_string "$(cat "$BODY_FILE")" "accessToken")"
  if [ -z "$token" ]; then
    echo "  [LỖI] Không đọc được accessToken cho vai trò $label"
    FAIL_COUNT=$((FAIL_COUNT + 1))
    LAST_TOKEN=""
    return 1
  fi

  echo "        Email: $email (đã nhận token, ẩn giá trị)"
  LAST_TOKEN="$token"
  return 0
}

SEED_ADMIN_EMAIL=""
SEED_ADMIN_PASSWORD=""
SEED_TECHNICIAN_EMAIL="technician@labdesk.local"
SEED_TECHNICIAN_PASSWORD=""
SEED_LECTURER_EMAIL="lecturer@labdesk.local"
SEED_LECTURER_PASSWORD=""
SEED_STUDENT_EMAIL="student@labdesk.local"
SEED_STUDENT_PASSWORD=""

load_env_file "$ENV_FILE"

MISSING_VARS=()
for required in SEED_ADMIN_EMAIL SEED_ADMIN_PASSWORD SEED_TECHNICIAN_PASSWORD SEED_LECTURER_PASSWORD SEED_STUDENT_PASSWORD; do
  if [ -z "${!required}" ]; then
    MISSING_VARS+=("$required")
  fi
done
if [ "${#MISSING_VARS[@]}" -gt 0 ]; then
  echo "Lỗi: thiếu các biến sau trong $ENV_FILE: ${MISSING_VARS[*]}" >&2
  echo "Hãy điền đủ theo .env.example, đặt SEED_ENABLE_DEMO_DATA=true và chạy 'docker compose up -d'." >&2
  exit 1
fi

echo "================================================================"
echo "DEMO LABDESK API ($BASE_URL)"
echo "================================================================"

echo ""
echo "1. Kiểm tra sức khỏe hệ thống (GET /healthz)"
STATUS="$(http_call GET "$BASE_URL/healthz")"
check_status "GET /healthz" "200" "$STATUS"
echo "        Phản hồi: $(cat "$BODY_FILE")"

echo ""
echo "2. Đăng nhập 4 vai trò (POST /api/auth/login)"
LAST_TOKEN=""
login_role "Admin" "$SEED_ADMIN_EMAIL" "$SEED_ADMIN_PASSWORD" && ADMIN_TOKEN="$LAST_TOKEN"
login_role "Technician" "$SEED_TECHNICIAN_EMAIL" "$SEED_TECHNICIAN_PASSWORD" && TECH_TOKEN="$LAST_TOKEN"
login_role "Lecturer" "$SEED_LECTURER_EMAIL" "$SEED_LECTURER_PASSWORD" && LECTURER_TOKEN="$LAST_TOKEN"
login_role "Student" "$SEED_STUDENT_EMAIL" "$SEED_STUDENT_PASSWORD" && STUDENT_TOKEN="$LAST_TOKEN"

if [ -z "$ADMIN_TOKEN" ] || [ -z "$TECH_TOKEN" ] || [ -z "$LECTURER_TOKEN" ] || [ -z "$STUDENT_TOKEN" ]; then
  echo ""
  echo "Không đăng nhập đủ 4 vai trò (nếu vừa chạy demo bước 429, hãy đợi 60 giây rồi chạy lại)." >&2
  exit 1
fi

echo ""
echo "3. Xem danh sách phòng máy (GET /api/labs)"
STATUS="$(http_call GET "$BASE_URL/api/labs?page=1&pageSize=20" "$STUDENT_TOKEN")"
check_status "Student xem danh sách phòng máy" "200" "$STATUS"
LAB_COUNT="$(grep -o '"location"' "$BODY_FILE" | wc -l | tr -d ' ')"
echo "        Số phòng máy trả về: $LAB_COUNT"

echo ""
echo "4. Student tạo phiếu, Technician chuyển trạng thái, xem lịch sử, thêm bình luận"
STATUS="$(http_call GET "$BASE_URL/api/tickets?page=1&pageSize=50" "$STUDENT_TOKEN")"
check_status "Lấy machineId mẫu từ danh sách phiếu" "200" "$STATUS"
MACHINE_ID="$(extract_json_string "$(cat "$BODY_FILE")" "machineId")"
if [ -z "$MACHINE_ID" ]; then
  echo "  [LỖI] Không tìm thấy machineId từ dữ liệu mẫu (hãy kiểm tra SEED_ENABLE_DEMO_DATA=true)."
  FAIL_COUNT=$((FAIL_COUNT + 1))
  exit 1
fi

CREATE_BODY="{\"machineId\":\"$MACHINE_ID\",\"category\":2,\"priority\":1,\"title\":\"Demo mat mang phong lab\",\"description\":\"Phieu tao tu demo.sh de kiem tra luong xu ly.\"}"
STATUS="$(http_call POST "$BASE_URL/api/tickets" "$STUDENT_TOKEN" "$CREATE_BODY")"
check_status "Student tạo phiếu (POST /api/tickets)" "201" "$STATUS"
if [ "$STATUS" = "201" ]; then
  CREATED_TICKET_ID="$(extract_json_string "$(cat "$BODY_FILE")" "id")"
  CREATED_TICKET_CODE="$(extract_json_string "$(cat "$BODY_FILE")" "code")"
  TICKET_NEEDS_CLEANUP=1
  echo "        Mã phiếu vừa tạo: $CREATED_TICKET_CODE"
fi

if [ -n "$CREATED_TICKET_ID" ]; then
  STATUS="$(http_call PATCH "$BASE_URL/api/tickets/$CREATED_TICKET_ID/status" "$TECH_TOKEN" '{"status":1}')"
  check_status "Technician nhận phiếu (New -> Assigned)" "200" "$STATUS"

  STATUS="$(http_call PATCH "$BASE_URL/api/tickets/$CREATED_TICKET_ID/status" "$TECH_TOKEN" '{"status":2}')"
  check_status "Technician bắt đầu xử lý (Assigned -> InProgress)" "200" "$STATUS"

  STATUS="$(http_call GET "$BASE_URL/api/tickets/$CREATED_TICKET_ID" "$TECH_TOKEN")"
  check_status "Technician xem chi tiết và lịch sử phiếu" "200" "$STATUS"
  HISTORY_COUNT="$(grep -o '"toStatus"' "$BODY_FILE" | wc -l | tr -d ' ')"
  echo "        Số bản ghi lịch sử (history): $HISTORY_COUNT"

  COMMENT_BODY='{"content":"Ky thuat vien da tiep nhan va dang kiem tra day mang."}'
  STATUS="$(http_call POST "$BASE_URL/api/tickets/$CREATED_TICKET_ID/comments" "$TECH_TOKEN" "$COMMENT_BODY")"
  check_status "Technician thêm bình luận" "201" "$STATUS"

  STATUS="$(http_call GET "$BASE_URL/api/tickets/$CREATED_TICKET_ID/comments?page=1&pageSize=20" "$STUDENT_TOKEN")"
  check_status "Student xem bình luận phiếu" "200" "$STATUS"
  COMMENT_COUNT="$(grep -o '"authorId"' "$BODY_FILE" | wc -l | tr -d ' ')"
  echo "        Số bình luận: $COMMENT_COUNT"
fi

echo ""
echo "5. Kiểm thử các trường hợp lỗi bảo mật và nghiệp vụ"
STATUS="$(http_call GET "$BASE_URL/api/labs")"
check_status "Truy cập không token (GET /api/labs)" "401" "$STATUS"

STATUS="$(http_call GET "$BASE_URL/api/users" "$STUDENT_TOKEN")"
check_status "Student gọi API của Admin (GET /api/users)" "403" "$STATUS"

if [ -n "$CREATED_TICKET_ID" ]; then
  STATUS="$(http_call GET "$BASE_URL/api/tickets/$CREATED_TICKET_ID" "$LECTURER_TOKEN")"
  check_status "Lecturer xem phiếu của Student (ẩn tồn tại phiếu)" "404" "$STATUS"

  DUP_BODY="{\"machineId\":\"$MACHINE_ID\",\"category\":2,\"priority\":1,\"title\":\"Demo trung phieu\",\"description\":\"Gui trung cung may va loai su co dang mo.\"}"
  STATUS="$(http_call POST "$BASE_URL/api/tickets" "$STUDENT_TOKEN" "$DUP_BODY")"
  check_status "Tạo trùng phiếu đang mở cùng máy và loại sự cố" "409" "$STATUS"
fi

HTML_BODY="{\"machineId\":\"$MACHINE_ID\",\"category\":3,\"priority\":1,\"title\":\"<script>alert(1)</script>\",\"description\":\"Du lieu chua the HTML\"}"
STATUS="$(http_call POST "$BASE_URL/api/tickets" "$STUDENT_TOKEN" "$HTML_BODY")"
check_status "Tạo phiếu có thẻ HTML trong tiêu đề" "400" "$STATUS"

if [ -n "$CREATED_TICKET_ID" ]; then
  echo ""
  echo "   Dọn dẹp phiếu demo để chạy lại không bị trùng / hết hạn mức:"
  STATUS="$(http_call PATCH "$BASE_URL/api/tickets/$CREATED_TICKET_ID/status" "$TECH_TOKEN" '{"status":3,"note":"Da xu ly xong su co demo"}')"
  check_status "Technician đánh dấu đã xử lý (InProgress -> Resolved)" "200" "$STATUS"

  STATUS="$(http_call PATCH "$BASE_URL/api/tickets/$CREATED_TICKET_ID/status" "$STUDENT_TOKEN" '{"status":4}')"
  check_status "Student đóng phiếu (Resolved -> Closed)" "200" "$STATUS"
  if [ "$STATUS" = "200" ]; then
    TICKET_NEEDS_CLEANUP=0
  fi
fi

echo ""
echo "6. Admin xem báo cáo JSON và CSV (GET /api/reports/...)"
STATUS="$(http_call GET "$BASE_URL/api/reports/ticket-summary" "$ADMIN_TOKEN")"
check_status "Báo cáo tổng hợp phiếu (JSON)" "200" "$STATUS"
echo "        JSON: $(cat "$BODY_FILE")"

STATUS="$(http_call GET "$BASE_URL/api/reports/ticket-summary?format=csv" "$ADMIN_TOKEN")"
check_status "Báo cáo tổng hợp phiếu (CSV)" "200" "$STATUS"
echo "        CSV:"
sed '1s/^\xef\xbb\xbf//' "$BODY_FILE" | sed 's/^/          /'

STATUS="$(http_call GET "$BASE_URL/api/reports/top-machines?limit=5" "$ADMIN_TOKEN")"
check_status "Báo cáo top 5 máy hỏng nhiều nhất (JSON)" "200" "$STATUS"

echo ""
echo "7. Đăng nhập sai liên tục để kích hoạt rate limit (429)"
RATE_LIMITED_STATUS=""
ATTEMPT=0
ATTEMPTS_LOG=""
for i in $(seq 1 15); do
  ATTEMPT="$i"
  BAD_BODY='{"email":"ratelimit-demo@example.invalid","password":"wrong-password-123"}'
  CODE="$(http_call POST "$BASE_URL/api/auth/login" "" "$BAD_BODY")"
  if [ -z "$ATTEMPTS_LOG" ]; then
    ATTEMPTS_LOG="$CODE"
  else
    ATTEMPTS_LOG="$ATTEMPTS_LOG, $CODE"
  fi
  if [ "$CODE" = "429" ]; then
    RATE_LIMITED_STATUS="$CODE"
    break
  fi
done
echo "        Chuỗi HTTP status ($ATTEMPT lần): $ATTEMPTS_LOG"
check_status "Rate limit đăng nhập sai liên tục" "429" "${RATE_LIMITED_STATUS:-$CODE}"

echo ""
echo "================================================================"
echo "TỔNG KẾT: $PASS_COUNT đạt, $FAIL_COUNT lỗi"
echo "Lưu ý: giới hạn đăng nhập là 10 lần/phút/IP; đợi 60 giây trước khi chạy lại."
echo "================================================================"

[ "$FAIL_COUNT" -eq 0 ]
