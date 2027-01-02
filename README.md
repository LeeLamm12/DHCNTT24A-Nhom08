# LabDesk

[![CI](https://github.com/LeeLamm12/DHCNTT24A-Nhom08/actions/workflows/ci.yml/badge.svg)](https://github.com/LeeLamm12/DHCNTT24A-Nhom08/actions/workflows/ci.yml)

Hệ thống quản lý báo hỏng máy phòng thực hành — Đồ án môn **IN4211**, đề tài **ĐT17**, **Nhóm 08**, lớp **DHCNTT24A**.

Kho mã nguồn: [LeeLamm12/DHCNTT24A-Nhom08](https://github.com/LeeLamm12/DHCNTT24A-Nhom08)

## 1. Đề tài và chức năng chính

LabDesk là backend ASP.NET Core Web API kèm trang web báo hỏng qua mã QR, phục vụ tiếp nhận và theo dõi sự cố máy tính tại phòng thực hành theo mô hình phân quyền 4 vai trò (`Student`, `Lecturer`, `Technician`, `Admin`).

Các chức năng hiện có trên nhánh `main`:

- **Xác thực và quản lý phiên (`/api/auth`)**: đăng ký tài khoản `Student`, đăng nhập cấp JWT (`accessToken`, mặc định 60 phút) kèm refresh token, làm mới token, đăng xuất. Mật khẩu băm bằng Argon2. Giới hạn 10 yêu cầu/phút/IP.
- **Quản lý người dùng (`/api/users`, chỉ `Admin`)**: xem danh sách có lọc theo vai trò và phân trang, tạo tài khoản `Lecturer`/`Technician`, khóa/mở khóa tài khoản.
- **Quản lý phòng máy (`/api/labs`)**: xem danh sách (tìm kiếm, phân trang, sắp xếp) và xem chi tiết cho người đã đăng nhập; thêm, sửa, xóa chỉ dành cho `Admin`.
- **Quản lý phiếu báo hỏng và bình luận (`/api/tickets`)**:
  - `Student`, `Lecturer` tạo phiếu (tối đa 5 phiếu đang mở mỗi người báo, không trùng phiếu đang mở cùng máy và cùng loại sự cố; `Student` chọn tối đa mức `Normal`, `Lecturer` tối đa mức `High`).
  - Xem danh sách (lọc theo trạng thái, mức ưu tiên, quá hạn, từ khóa, phòng, máy, khoảng thời gian; sắp xếp, phân trang) và chi tiết kèm lịch sử.
  - Chuyển trạng thái và đổi mức ưu tiên theo quyền của từng vai trò.
  - Thêm và xem bình luận của phiếu.
- **SLA và tác vụ nền**: tính hạn xử lý theo cấu hình trong `appsettings.json` (`Critical`: 4 giờ, `High`: 24 giờ, `Normal`: 72 giờ, `Low`: 168 giờ); tự động đánh dấu phiếu quá hạn (`OverdueTicketMarker`, chu kỳ 1 phút) và tự động đóng phiếu đã xử lý xong sau `AutoClose:Days` ngày (`ResolvedTicketCloser`, mặc định 7 ngày, chu kỳ 1 phút).
- **Báo cáo và xuất dữ liệu (`/api/reports`, chỉ `Admin`, dùng Dapper)**: `ticket-summary`, `top-machines` (`limit` từ 1 đến 100, mặc định 10), `overdue-tickets` (phân trang JSON với `page`, `pageSize` từ 1 đến 100, mặc định 20; `format=csv` xuất toàn bộ); hỗ trợ `format=json` hoặc `format=csv` (UTF-8 BOM, chống CSV formula injection).
- **Trang báo hỏng qua mã QR (`/report?token=...`)**: giao diện HTML/CSS/JS thuần bằng tiếng Việt, responsive cho điện thoại, không dùng script/style inline, áp dụng CSP riêng, chèn dữ liệu bằng `textContent`, lưu `accessToken` trong biến bộ nhớ (không dùng `localStorage`).
- **Bảo mật và vận hành**: security headers (`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, CSP nghiêm ngặt, `Cache-Control: no-store` cho `/api`), xử lý ngoại lệ toàn cục trả ProblemDetails, kiểm tra dữ liệu đầu vào (`NoHtmlAttribute`), CORS theo cấu hình, rate limiting (`auth`: 10/phút/IP, `qr-codes`: 30/phút/IP), endpoint kiểm tra sức khỏe `/healthz`, container Docker chạy bằng non-root user (`$APP_UID`).

> Lưu ý: trên nhánh `main` hiện tại đã có dịch vụ ký/xác thực token QR (`QrTokenService`) và giao diện `/report?token=...`, nhưng các controller cho `machines` và `qr-codes` (`GET /api/qr-codes/{token}`) chưa có trên `main`.

## 2. Công nghệ và cấu trúc 5 project

### Công nghệ

- .NET 10, ASP.NET Core Web API, OpenAPI & Swagger UI
- PostgreSQL 16, Entity Framework Core (Npgsql), Dapper (truy vấn báo cáo)
- ASP.NET Core Identity, Argon2 (`Konscious.Security.Cryptography.Argon2`), JWT và Refresh Token
- xUnit, FluentAssertions, Moq, `Microsoft.AspNetCore.Mvc.Testing`, EF Core SQLite (test)
- Docker, Docker Compose, GitHub Actions (quét gói dễ bị tổn thương, build, test thu thập code coverage, publish image lên GHCR)

### Cấu trúc solution

| Project | Vai trò |
|---|---|
| `LabDesk.Domain` | Thực thể (`Lab`, `Machine`, `Ticket`, `TicketHistory`, `TicketComment`, `Roles`), enum, giao diện repository, bộ lọc truy vấn và quy tắc nghiệp vụ |
| `LabDesk.Application` | Use case (Auth, Users, Labs, Machines, Tickets, Reports), DTO, validator, quy tắc phân quyền và abstraction |
| `LabDesk.Infrastructure` | EF Core (`AppDbContext`, migration, repository), Dapper (`DapperTicketReportQuery`, xuất JSON/CSV), Identity, Argon2, JWT, refresh token, `QrTokenService`, SLA, `IdentitySeeder`, `DbSeeder`, tác vụ nền |
| `LabDesk.API` | Controller (`Auth`, `Users`, `Labs`, `Tickets`, `Reports`), middleware (`SecurityHeadersMiddleware`, `GlobalExceptionHandler`), policy phân quyền, contract request, trang tĩnh `/report` (`wwwroot/`), OpenAPI/Swagger, rate limiting, `/healthz` |
| `LabDesk.Tests` | Unit test và test tích hợp |

## 3. Chạy bằng Docker

Yêu cầu: Git và Docker Desktop (hoặc Docker Engine có Compose v2).

```powershell
git clone https://github.com/LeeLamm12/DHCNTT24A-Nhom08.git
cd DHCNTT24A-Nhom08
Copy-Item .env.example .env
```

Mở `.env` và cấu hình các biến theo mẫu trong [`.env.example`](.env.example):

| Biến | Mặc định trong `.env.example` | Ý nghĩa |
|---|---|---|
| `POSTGRES_DB` | `labdesk` | Tên cơ sở dữ liệu PostgreSQL |
| `POSTGRES_USER` | `labdesk` | Tên người dùng PostgreSQL |
| `POSTGRES_PASSWORD` | `change-me` | Mật khẩu PostgreSQL (cần đổi khỏi giá trị mẫu) |
| `JWT_KEY` | `change-me-...` | Khóa ký JWT ngẫu nhiên, tối thiểu 32 byte/ký tự |
| `QR_SECRET` | `change-me-...` | Khóa ngẫu nhiên riêng để ký/xác thực tem QR |
| `SEED_ENABLE_ADMIN` | `false` | Đặt `true` để tự tạo tài khoản `Admin` khi khởi động |
| `SEED_ADMIN_EMAIL` | `admin@labdesk.local` | Email tài khoản `Admin` |
| `SEED_ADMIN_PASSWORD` | *(trống)* | Mật khẩu `Admin` (theo cấu hình Identity: tối thiểu 8 ký tự, có chữ thường, chữ hoa, chữ số và ký tự đặc biệt) |
| `SEED_ENABLE_DEMO_DATA` | `false` | Đặt `true` để seed dữ liệu mẫu (4 tài khoản, 2 phòng máy, 10 máy, 7 phiếu) |
| `SEED_TECHNICIAN_EMAIL` | `technician@labdesk.local` | Email tài khoản `Technician` mẫu |
| `SEED_TECHNICIAN_PASSWORD` | *(trống)* | Mật khẩu tài khoản `Technician` mẫu |
| `SEED_LECTURER_EMAIL` | `lecturer@labdesk.local` | Email tài khoản `Lecturer` mẫu |
| `SEED_LECTURER_PASSWORD` | *(trống)* | Mật khẩu tài khoản `Lecturer` mẫu |
| `SEED_STUDENT_EMAIL` | `student@labdesk.local` | Email tài khoản `Student` mẫu |
| `SEED_STUDENT_PASSWORD` | *(trống)* | Mật khẩu tài khoản `Student` mẫu |

Khởi chạy hệ thống:

```powershell
docker compose up -d --build
```

Thông tin chạy theo [`docker-compose.yml`](docker-compose.yml):

- Cổng API: `8080:8080` (`http://localhost:8080`).
- Compose đặt `Database__AutoMigrate=true` và `Swagger__Enabled=true` để tiện chạy local/demo. Không dùng nguyên cấu hình này cho production (khi triển khai thật, đặt `Database__AutoMigrate=false`, chạy migration có kiểm soát và đặt sau reverse proxy có TLS).
- Container API chạy với user không phải root (`USER $APP_UID`).
- Kiểm tra trạng thái: `http://localhost:8080/healthz`.
- Image dựng sẵn bởi CI: `ghcr.io/leelamm12/labdesk-api:latest`.
- Dừng hệ thống: `docker compose down`.

*(Khi chạy trực tiếp không qua Docker theo `LabDesk.API/Properties/launchSettings.json`, URL mặc định là `http://localhost:5129` và `https://localhost:7036`.)*

## 4. Đường dẫn Swagger và trang `/report?token=...`

| Đường dẫn | URL (Docker) | Ghi chú |
|---|---|---|
| Swagger UI | `http://localhost:8080/swagger` | Tài liệu OpenAPI tại `/openapi/v1.json`; chỉ bật khi môi trường `Development` hoặc `Swagger:Enabled=true` |
| Trang báo hỏng | `http://localhost:8080/report?token=<qr-token>` | Giao diện HTML/CSS/JS thuần, áp dụng CSP riêng cho `/report` |
| Health check | `http://localhost:8080/healthz` | Trả `200 OK` với `{ "status": "ok" }` |

### Dùng thử trên Swagger

1. Gọi `POST /api/auth/register` để tạo tài khoản `Student`, hoặc dùng tài khoản seed đã cấu hình trong `.env`.
2. Gọi `POST /api/auth/login` và sao chép giá trị `accessToken`.
3. Nhấn **Authorize** trên Swagger UI, dán token để gọi các endpoint yêu cầu xác thực.

### Trang báo hỏng `/report?token=...`

1. Khi mở trang, client gọi `GET /api/qr-codes/{token}` để lấy thông tin máy (`machineId`, `machineCode`, `labId`, `labName`, `status`). Nếu thiếu token, token sai hoặc máy đã `Retired` (`status = 1`), trang hiển thị thông báo lỗi và ẩn form.
2. Đăng nhập qua `POST /api/auth/login` (giữ `accessToken` trong biến bộ nhớ, không lưu vào `localStorage`).
3. Gửi phiếu sự cố qua `POST /api/tickets` (chỉ tài khoản `Student` và `Lecturer` được phép báo hỏng).

*(Trên nhánh `main` hiện tại, endpoint `GET /api/qr-codes/{token}` chưa được merge nên khi truy cập `/report?token=...` trang sẽ báo lỗi không tìm thấy mã QR cho đến khi nhánh QR được hợp nhất.)*

## 5. Tài khoản mẫu theo từng vai trò

Hệ thống không hardcode mật khẩu trong mã nguồn. Khi chạy bằng Docker, bạn tự đặt mật khẩu trong `.env`.

| Vai trò | Email mẫu (`.env.example`) | Cách tạo tài khoản |
|---|---|---|
| `Admin` | `admin@labdesk.local` | Đặt `SEED_ENABLE_ADMIN=true`, `SEED_ADMIN_EMAIL` và `SEED_ADMIN_PASSWORD` trong `.env` |
| `Technician` | `technician@labdesk.local` | Đặt `SEED_ENABLE_DEMO_DATA=true` và đủ 4 mật khẩu seed, hoặc `Admin` tạo qua `POST /api/users` |
| `Lecturer` | `lecturer@labdesk.local` | Đặt `SEED_ENABLE_DEMO_DATA=true` và đủ 4 mật khẩu seed, hoặc `Admin` tạo qua `POST /api/users` |
| `Student` | `student@labdesk.local` | Đặt `SEED_ENABLE_DEMO_DATA=true` và đủ 4 mật khẩu seed, hoặc tự đăng ký qua `POST /api/auth/register` |

Lưu ý khi seed dữ liệu mẫu (`DbSeeder`):

- Cần đặt `SEED_ENABLE_DEMO_DATA=true`, cả 4 email phải khác nhau và đủ cả 4 mật khẩu; nếu thiếu bất kỳ biến nào thì toàn bộ dữ liệu mẫu sẽ bị bỏ qua.
- Dữ liệu mẫu gồm 2 phòng máy (`LabDesk Computer Lab A`, `LabDesk Computer Lab B`), 10 máy (`DEMO-PC-001` đến `DEMO-PC-010`) và 7 phiếu ở các trạng thái khác nhau (trong đó có 1 phiếu quá hạn).
- Đổi mật khẩu trong `.env` sau khi tài khoản đã được tạo sẽ **không** ghi đè mật khẩu cũ.

## 6. Chạy test

Yêu cầu: .NET 10 SDK.

```powershell
dotnet test -m:1 -p:UseSharedCompilation=false
```

Trên GitHub Actions CI, workflow chạy build và test ở cấu hình `Release` kèm thu thập code coverage (`coverage/**/coverage.cobertura.xml`).

## 7. Huy hiệu CI

Workflow [`.github/workflows/ci.yml`](.github/workflows/ci.yml) gồm 2 job:
- `build-test`: restore, quét gói dễ bị tổn thương (`dotnet list package --vulnerable --include-transitive`), build `Release`, chạy test và upload artifact `coverage`.
- `publish`: khi push lên `main`, build và đẩy Docker image lên `ghcr.io/leelamm12/labdesk-api`.

## 8. Phân công

| Thành viên | Chức năng |
|---|---|
| Sơn Lê Lam (nhóm trưởng) | Khung solution, CI, Docker, hạ tầng test, xác thực, phân quyền, phiếu, DbContext, repository, Unit of Work, tự đóng phiếu, form báo hỏng |
| Hân | Phòng máy, bình luận phiếu, security headers, CORS, validation, chống SQL Injection, phân trang và lọc, quét lỗ hổng |
| Kiệt | Domain và use case máy, dịch vụ token QR |
| Khang | Dữ liệu mẫu, test SQLite, SLA, đánh dấu trễ, báo cáo Dapper, xuất JSON/CSV |
| Y | — |

## Tài liệu liên quan

- [User stories](docs/user-stories.md)
- [Sơ đồ lớp](docs/class-diagram.md)
- [Đối chiếu OWASP API Security Top 10](docs/owasp-api-top10.md)
