# LabDesk: đối chiếu OWASP API Security Top 10 (2023)

Đối chiếu trên `main`, commit `3f40541`, ngày 27/12/2026. 221 test đạt.
Mức: **Đạt** (có biện pháp cho rủi ro chính), **Một phần** (còn thiếu), **Không áp dụng**.

| Mã | Rủi ro | Mức | Đã có (bằng chứng) | Còn thiếu |
|---|---|---|---|---|
| API1 | Broken Object Level Authorization | Đạt | `TicketPermissions.CanView`, trả 404 cho phiếu người khác; test `ChangeStatus_OtherStudentsTicket_...`, `ListTickets_AsStudentB_...`, `GetById_OtherReporter_ReturnsNotFound` | API bình luận đã dùng `TicketPermissions.CanView`; kiểm lại khi thêm API máy, QR |
| API2 | Broken Authentication | Một phần | Argon2id; JWT kiểm issuer, audience, chữ ký, hạn; xoay vòng refresh token; thu hồi khi khóa; rate limit 10 lần/phút/IP; test token giả, `alg=none`, hết hạn | Không khóa tài khoản theo số lần sai; access token còn hiệu lực đến khi hết hạn; đăng ký email trùng trả 409 (dò được email); Docker chỉ chạy HTTP |
| API3 | Broken Object Property Level Authorization | Đạt | DTO riêng cho request; vai trò không nhận từ đăng ký; test `Register_WithRoleAdminInPayload_...` | Rà lại DTO của API mới |
| API4 | Unrestricted Resource Consumption | Một phần | `pageSize` tối đa 100; giới hạn độ dài trường; rate limit cho `/api/auth` | Tạo phiếu và các API khác chưa rate limit |
| API5 | Broken Function Level Authorization | Đạt | Policy `AdminOnly`, `Reporter`; kiểm quyền chuyển trạng thái; test `List_WithStudentToken_ReturnsForbidden`, `Create_NonAdmin_ReturnsForbidden`, `ChangePriority_Reporter_ReturnsForbidden` | Kiểm lại khi thêm endpoint |
| API6 | Unrestricted Access to Sensitive Business Flows | Một phần | Mở lại phiếu tối đa 2 lần; chỉ vai trò người báo được tạo phiếu | Chưa chống tạo tài khoản hoặc phiếu hàng loạt (ngoài rate limit auth) |
| API7 | Server Side Request Forgery | Không áp dụng | API không gọi URL do người dùng cung cấp | Xét lại nếu thêm tính năng tải từ URL |
| API8 | Security Misconfiguration | Một phần | Lỗi 500 không lộ chi tiết ngoài Development; CORS mặc định không cho origin nào; bí mật nằm trong `.env`; `SecurityHeadersMiddleware` đặt nosniff, X-Frame-Options, Referrer-Policy, CSP (trừ Swagger), `no-store` cho `/api`; tắt header `Server` | Chưa có HTTPS; container chạy bằng root; lỗi `ArgumentException`/`InvalidOperationException` trả nguyên thông báo |
| API9 | Improper Inventory Management | Đạt | Route gom theo controller; tài liệu OpenAPI v1 (`/openapi/v1.json`) và Swagger UI (`/swagger`), không có endpoint lỗi thời (deprecated); bật ở Development hoặc khi `Swagger:Enabled=true` | Bổ sung kiểm kê khi mở thêm phiên bản API |
| API10 | Unsafe Consumption of APIs | Không áp dụng | Không dùng API bên thứ ba | |

## Ngoài Top 10, nên nêu trong báo cáo

- Đăng nhập thất bại chưa được ghi log riêng, khó phát hiện dò mật khẩu.
- CI đã quét gói có lỗ hổng (`dotnet list package --vulnerable --include-transitive`) và thất bại khi phát hiện; kho bật Dependabot, secret scanning.
