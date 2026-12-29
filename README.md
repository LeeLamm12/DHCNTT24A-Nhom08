# LabDesk
[![CI](https://github.com/LeeLamm12/DHCNTT24A-Nhom08/actions/workflows/ci.yml/badge.svg)](https://github.com/LeeLamm12/DHCNTT24A-Nhom08/actions/workflows/ci.yml)

API báo hỏng máy phòng lab. Đồ án môn IN4211 (đề tài ĐT17), Nhóm 08.

Kho mã nguồn: [DHCNTT24A-Nhom08](https://github.com/LeeLamm12/DHCNTT24A-Nhom08)

## Công nghệ

- .NET 10, ASP.NET Core Web API, Swagger UI
- PostgreSQL 16, Entity Framework Core
- ASP.NET Core Identity, JWT và refresh token
- Docker Compose, GitHub Actions

## Cấu trúc

| Project | Nội dung |
|---|---|
| `LabDesk.Domain` | Thực thể và quy tắc nghiệp vụ |
| `LabDesk.Application` | Các use case |
| `LabDesk.Infrastructure` | EF Core, Identity, token |
| `LabDesk.API` | Controller, phân quyền, xử lý lỗi |
| `LabDesk.Tests` | Unit test và test tích hợp |

## Chạy bằng Docker

Cần có Git và Docker Desktop.

```powershell
git clone https://github.com/LeeLamm12/DHCNTT24A-Nhom08.git
cd DHCNTT24A-Nhom08
Copy-Item .env.example .env
```

Mở `.env` và điền:

| Biến | Ý nghĩa |
|---|---|
| `POSTGRES_PASSWORD` | Mật khẩu cơ sở dữ liệu |
| `JWT_KEY` | Chuỗi ngẫu nhiên, ít nhất 32 ký tự |
| `QR_SECRET` | Chuỗi ngẫu nhiên khác cho tem QR |
| `SEED_ENABLE_ADMIN` | Đặt `true` để tạo tài khoản Admin |
| `SEED_ADMIN_EMAIL` | Email của Admin |
| `SEED_ADMIN_PASSWORD` | Ít nhất 8 ký tự, có chữ hoa, chữ thường, số và ký tự đặc biệt |

Sau đó chạy:

```powershell
docker compose up -d --build
```

`docker-compose.yml` dành cho môi trường local/demo. Compose đặt `Database__AutoMigrate=true`, nên API tự chạy migration đang chờ khi khởi động. Không dùng nguyên cấu hình này cho production. Ở production, đặt `Database__AutoMigrate=false` và chạy migration riêng theo quy trình triển khai có kiểm soát.

- Swagger: http://localhost:8080/swagger
- Kiểm tra trạng thái: http://localhost:8080/healthz

Đổi `SEED_ADMIN_PASSWORD` sau khi Admin đã được tạo thì mật khẩu cũ vẫn giữ nguyên.

Dừng hệ thống bằng `docker compose down`.

## Tài khoản mẫu

| Vai trò | Cách có tài khoản |
|---|---|
| Admin | Email `admin@labdesk.local`, mật khẩu do bạn đặt trong `.env` |
| Student | Tự đăng ký qua `POST /api/auth/register` |
| Lecturer, Technician | Admin tạo qua `POST /api/users` |

Muốn có sẵn phòng, máy và phiếu mẫu, đặt `SEED_ENABLE_DEMO_DATA=true` trong `.env`, rồi điền `SEED_ADMIN_PASSWORD`, `SEED_TECHNICIAN_PASSWORD`, `SEED_LECTURER_PASSWORD` và `SEED_STUDENT_PASSWORD`. Thiếu một mật khẩu thì toàn bộ dữ liệu mẫu bị bỏ qua.

Image có sẵn: `ghcr.io/leelamm12/labdesk-api:latest`

## Dùng thử trên Swagger

1. Gọi `POST /api/auth/register` để tạo tài khoản Student, hoặc dùng tài khoản Admin ở trên.
2. Gọi `POST /api/auth/login`, sao chép `accessToken`.
3. Bấm **Authorize**, dán token.

| Nhóm API | Ai dùng |
|---|---|
| `/api/auth` | Mọi người (tối đa 10 lần mỗi phút cho một IP) |
| `/api/users` | Admin |
| `/api/labs` | Xem: người đã đăng nhập. Thêm, sửa, xóa: Admin |
| `/api/tickets` | Người đã đăng nhập, phạm vi theo vai trò |

## Chạy test

Cần .NET 10 SDK.

```powershell
dotnet build -c Release
dotnet test -c Release
```

## Hạn chế hiện tại

- Bản Docker chạy HTTP trên localhost. Triển khai thật cần đặt sau reverse proxy có TLS.

## Phân công

| Thành viên | Phần phụ trách |
|---|---|
| Sơn Lê Lam (nhóm trưởng) | Khung, CI, Docker, cơ sở dữ liệu (EF Core), phiếu, xác thực, phân quyền, test |
| Hân | Phòng máy, bảo mật đầu vào, phân trang, bình luận |
| Kiệt | Máy, tem QR |
| Khang | Dữ liệu mẫu, SLA, báo cáo |
| Y | Thông báo |

Đây là phân công, tiến độ xem ở [bảng Projects](https://github.com/LeeLamm12?tab=projects).

## Tài liệu

- [User stories](docs/user-stories.md)
- [Sơ đồ lớp](docs/class-diagram.md)
- [Đối chiếu OWASP API Security Top 10](docs/owasp-api-top10.md)
