# Báo cáo KH-09 — Cơ sở dữ liệu, SLA và báo cáo

> Báo cáo này đối chiếu với source hiện có trong repository. Đây là tài liệu chuẩn bị bảo vệ, không thay thế tài liệu phân công chính thức. Các phần chưa thấy triển khai được ghi rõ để tránh nhầm lẫn giữa code hiện hành và kiến thức minh họa.

## 1. Thiết kế cơ sở dữ liệu

### 1.1 Công nghệ và cách cấu hình

Ứng dụng dùng **PostgreSQL** làm cơ sở dữ liệu quan hệ. Entity Framework Core (EF Core) quản lý mô hình, ánh xạ entity, truy vấn LINQ và migration; provider **Npgsql.EntityFrameworkCore.PostgreSQL** kết nối EF Core với PostgreSQL. `LabDesk.Infrastructure/DependencyInjection.cs` đăng ký `AppDbContext` bằng `UseNpgsql` và connection string `Default`.

`AppDbContext` kế thừa `IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>`, nên ngoài các bảng nghiệp vụ còn có các bảng ASP.NET Core Identity. Các cấu hình nghiệp vụ được nạp tự động bằng `ApplyConfigurationsFromAssembly`. Quy ước trong context chuẩn hóa `DateTime` và `DateTime?` về UTC khi ghi và khi đọc.

Schema được quản lý qua migration. Trong `Program.cs`, ứng dụng chỉ gọi `Database.MigrateAsync()` khi `Database:AutoMigrate` bật. Migration `20261228120012_Kh01BusinessTableNamesAndTicketIndexes` đổi một số tên bảng nghiệp vụ sang chữ thường và thêm các chỉ mục cho ticket. `AppDbContextModelSnapshot.cs` là ảnh mô hình EF Core tại migration cuối hiện có, không phải bản dump trực tiếp của một database đang chạy.

### 1.2 Bảng và quan hệ nghiệp vụ

Các bảng nghiệp vụ chính dưới đây có khóa chính là `Id` kiểu `Guid`; giá trị ID được tạo ở ứng dụng (`ValueGeneratedNever`). Các cột enum như trạng thái, mức ưu tiên và loại sự cố được lưu dưới dạng chuỗi.

| Bảng | Cột chính, khóa và quan hệ theo cấu hình hiện tại |
|---|---|
| `labs` | Phòng lab; PK `Id`; cột `Name`, `Location`. `Name` có unique index. |
| `machines` | Máy; PK `Id`; cột `Code`, `LabId`, `Status`, `QrVersion`; FK `LabId → labs.Id`, xóa lab bị chặn (`Restrict`). Mỗi máy thuộc một lab theo FK; quan hệ không khai báo navigation collection trong cấu hình hiện tại. `Code` có unique index. |
| `tickets` | Phiếu; PK `Id`; cột `Code`, `MachineId`, `ReporterId`, `AssigneeId`, `Category`, `Priority`, `Title`, `Description`, `Status`, `CreatedAtUtc`, `DueAtUtc`, `ResolvedAtUtc`, `IsOverdue`, `OverdueAtUtc`, `ReopenCount`; FK `MachineId → machines.Id`, xóa máy bị chặn. `ReporterId` và `AssigneeId` là GUID nhưng cấu hình ticket hiện tại không khai báo FK tới bảng Identity. |
| `ticket_histories` | Lịch sử trạng thái; PK `Id`; cột `TicketId`, `FromStatus`, `ToStatus`, `ActorId`, `Note`, `OccurredAtUtc`; FK `TicketId → tickets.Id`, cascade khi ticket bị xóa. Lịch sử được ánh xạ qua backing field của `Ticket`. `ActorId` không có FK được khai báo trong cấu hình này. |
| `TicketComments` | Bình luận ticket; PK `Id`; cột `TicketId`, `AuthorId`, `Content`, `CreatedAt`; FK `TicketId → tickets.Id`, cascade. Migration hiện có giữ tên bảng này với kiểu PascalCase; cấu hình comment khai báo khóa và FK nhưng không gọi `ToTable`. `AuthorId` không có FK được khai báo tại cấu hình comment. |
| `refresh_tokens` | Refresh token; PK `Id`; cột `UserId`, `TokenHash`, `CreatedAtUtc`, `ExpiresAtUtc`, `RevokedAtUtc`, `ReplacedByHash`. Cấu hình có index `UserId`, nhưng không khai báo FK đến `AspNetUsers`. |

ASP.NET Core Identity tạo các bảng `AspNetUsers`, `AspNetRoles`, bảng nối user-role và các bảng claim/login/token. `AppUserConfiguration` bổ sung `FullName` bắt buộc, tối đa 100 ký tự, và `IsActive` mặc định `true`. Các khóa và quan hệ Identity do `IdentityDbContext` cùng provider EF Core cấu hình; migration ban đầu là nguồn để xác nhận tên/cấu trúc cụ thể.

```mermaid
erDiagram
    labs ||--o{ machines : contains
    machines ||--o{ tickets : receives
    tickets ||--o{ ticket_histories : records
    tickets ||--o{ TicketComments : has
    AspNetUsers ||--o{ AspNetUserRoles : membership
    AspNetRoles ||--o{ AspNetUserRoles : grants
```

Sơ đồ biểu diễn các quan hệ có FK hoặc quan hệ Identity. Không vẽ đường từ `tickets.ReporterId`, `tickets.AssigneeId`, `ticket_histories.ActorId` hay `refresh_tokens.UserId` tới user vì các cấu hình nghiệp vụ hiện tại không khai báo những FK đó.

### 1.3 Chỉ mục và Partial Unique Index

Các chỉ mục đáng chú ý trong `TicketConfiguration` và các cấu hình entity:

- `tickets.Code` là unique; hỗ trợ tra cứu theo mã và ngăn mã ticket trùng.
- `tickets.Status` và cặp `(Status, DueAtUtc)` hỗ trợ lọc trạng thái và tìm ticket theo trạng thái/hạn.
- `(MachineId, Category)` là **unique index có filter** chỉ áp dụng khi trạng thái thuộc `New`, `Assigned`, `InProgress`:

  ```sql
  CREATE UNIQUE INDEX ... ON tickets ("MachineId", "Category")
  WHERE "Status" IN ('New', 'Assigned', 'InProgress');
  ```

  Đây là Partial Unique Index trong PostgreSQL. Nó bảo đảm mỗi máy chỉ có tối đa một ticket đang mở cho cùng một loại sự cố, trong khi vẫn cho phép nhiều ticket đã đóng hoặc đã giải quyết của cùng cặp máy/loại. Quy tắc được kiểm tra ở ứng dụng qua `ExistsOpenAsync` và được database bảo vệ thêm khi có request đồng thời. Danh sách trạng thái mở trong repository là `New`, `Assigned`, `InProgress`.
- `tickets.MachineId`, `ReporterId`, `AssigneeId`; `machines.LabId`; `ticket_histories.TicketId`; `refresh_tokens.UserId` có index phục vụ truy vấn liên quan.
- `labs.Name`, `machines.Code`, `refresh_tokens.TokenHash` là unique. `TicketCommentConfiguration` có index ghép `(TicketId, CreatedAt)` để hỗ trợ lấy bình luận theo ticket và thời điểm.

Partial index được cấu hình bằng `.IsUnique().HasFilter(...)` trong `TicketConfiguration`, được migration KH-01 tạo bằng `CreateIndex(... unique: true, filter: ...)`, và được lặp lại trong model snapshot. `AppDbContextSchemaTests` kiểm tra metadata có index unique/filter phù hợp và thử chèn hai ticket đang mở trùng máy/loại để xác nhận database từ chối. Test dùng SQLite in-memory để kiểm tra mô hình; migration production được cấu hình cho Npgsql/PostgreSQL.

### 1.4 Đối chiếu nguồn schema

- **DbContext:** `LabDesk.Infrastructure/Persistence/AppDbContext.cs` khai báo DbSet, cấu hình Identity, conventions UTC và nạp entity configuration.
- **Entity configuration:** `LabDesk.Infrastructure/Persistence/Configurations/` định nghĩa bảng, cột, PK, FK và index.
- **Migration:** `20261224073101_InitialCreate` tạo schema ban đầu; `20261226161418_AddTicketComments` thêm comments; `20261228120012_Kh01BusinessTableNamesAndTicketIndexes` đổi tên bảng và thêm index ticket.
- **Snapshot:** `LabDesk.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs` lưu mô hình EF Core hiện tại để so sánh khi tạo migration tiếp theo.
- **Test schema:** `LabDesk.Tests/Infrastructure/AppDbContextSchemaTests.cs` kiểm tra tên bảng nghiệp vụ và một số index/constraint.

## 2. SLA

### 2.1 Quy tắc hiện hành

SLA xác định hạn xử lý bằng cách cộng số giờ cấu hình vào thời điểm bắt đầu UTC. Giá trị mặc định trong `SlaOptions` và `LabDesk.API/appsettings.json` là:

| Ưu tiên | Thời lượng mặc định |
|---|---:|
| Critical | 4 giờ |
| High | 24 giờ |
| Normal | 72 giờ |
| Low | 168 giờ (7 ngày) |

Các giá trị đọc từ section `Sla`. `DependencyInjection` bind cấu hình vào `SlaOptions`, kiểm tra tất cả số giờ phải dương và validate khi ứng dụng khởi động.

### 2.2 Abstraction và cách tính

`ISlaPolicy` (Application) định nghĩa `CalculateDueAt(Priority priority, DateTime fromUtc)`. `ConfiguredSlaPolicy` (Infrastructure) nhận `IOptions<SlaOptions>`, chọn số giờ tương ứng với priority rồi trả `fromUtc.AddHours(hours)`. Priority không hợp lệ gây `ArgumentOutOfRangeException`.

Policy được đăng ký scoped qua DI. Khi tạo ticket, `CreateTicketCommandHandler` lấy thời gian hiện tại từ `TimeProvider.GetUtcNow()` rồi dùng policy để tính `DueAtUtc`. Khi đổi priority, `ChangeTicketPriorityCommandHandler` tính lại hạn từ thời điểm đổi. Khi reopen, handler trạng thái cũng truyền hạn mới do policy tính vào entity. Đây là hạn theo thời gian liên tục; code hiện tại không biểu diễn lịch làm việc hay ngày nghỉ.

### 2.3 Đối chiếu test

`LabDesk.Tests/Infrastructure/ConfiguredSlaPolicyTests.cs` kiểm tra đủ bốn mức ưu tiên với các giá trị mặc định và xác nhận priority ngoài enum gây exception. `TimeProvider` được đăng ký mặc định là `TimeProvider.System` trong Infrastructure; test host có thể thay bằng `ManualClock` để cố định thời gian. Các test policy tập trung vào phép cộng giờ và không xác minh lịch làm việc/ngày nghỉ.

## 3. Đánh dấu ticket trễ

### 3.1 Quy tắc domain

`Ticket.MarkOverdue(nowUtc)` chỉ đổi trạng thái đánh dấu nếu ticket đang mở, chưa được đánh dấu và `nowUtc > DueAtUtc`. Khi thành công, method đặt `IsOverdue = true`, lưu `OverdueAtUtc = nowUtc` và trả `true`. Ticket không mở, đã overdue hoặc chưa qua hạn trả `false`; gọi lặp không ghi đè thời điểm đánh dấu ban đầu.

### 3.2 Luồng tự động trên main

`OverdueTicketMarker` là `BackgroundService` đăng ký bằng `AddHostedService`. Nó chờ `PeriodicTimer` có chu kỳ một phút; timer nhận `TimeProvider`. Mỗi tick, marker tạo `AsyncServiceScope` qua `IServiceScopeFactory`, resolve `MarkOverdueTicketsCommandHandler` rồi gọi handler. Lỗi trong lượt quét được ghi log; cancellation khi host dừng được xử lý để thoát vòng lặp.

Handler lấy thời điểm UTC từ `TimeProvider`, rồi gọi `TicketRepository.GetOverdueCandidatesAsync(nowUtc)`. Repository chọn ticket có trạng thái `New`, `Assigned` hoặc `InProgress`, `IsOverdue == false`, và `DueAtUtc < nowUtc`, sắp theo hạn rồi ID. Handler gọi `Ticket.MarkOverdue(nowUtc)` trên từng candidate và gọi `SaveChangesAsync` một lần nếu có ticket được đánh dấu. Handler trả về số ticket đã đánh dấu.

Hosted service có vòng đời singleton, còn handler, repository và `AppDbContext` là scoped. Marker chỉ giữ `IServiceScopeFactory`, tạo scope cho mỗi tick rồi resolve handler bên trong scope; nó không giữ dependency scoped trong singleton.

### 3.3 Test hiện có

`LabDesk.Tests/Domain/TicketTests.cs` kiểm tra điều kiện và kết quả của `Ticket.MarkOverdue`. `LabDesk.Tests/Application/MarkOverdueTicketsCommandHandlerTests.cs` kiểm tra handler lấy candidates, đánh dấu và lưu thay đổi. Trong danh sách test hiện có không thấy test riêng cho lịch tick của `OverdueTicketMarker`.

## 4. Báo cáo Dapper và xuất báo cáo

### 4.1 Truy vấn Dapper trên main

`DapperTicketReportQuery` là implementation production của `ITicketReportQuery`, được đăng ký scoped trong `LabDesk.Infrastructure/DependencyInjection.cs`. Nó mở `NpgsqlConnection` từ connection string `Default` và dùng Dapper để ánh xạ kết quả SQL vào DTO báo cáo. Các truy vấn truyền status và limit bằng parameter, không ghép giá trị vào chuỗi SQL.

| Truy vấn | Nội dung |
|---|---|
| Ticket summary | Đếm ticket theo từng trạng thái; tính trung bình số giờ xử lý từ các ticket đã có `ResolvedAtUtc`. |
| Top machines | Đếm ticket theo máy, sắp số lượng giảm dần rồi theo mã máy; giới hạn bằng parameter `@Limit`. |
| Overdue tickets | Lấy ticket có `IsOverdue = TRUE` và trạng thái đang mở; nối `machines` và `labs` để trả thông tin máy/phòng. |

`LabDesk.Tests/Infrastructure/DapperTicketReportQueryTests.cs` kiểm tra truy vấn báo cáo Dapper. `LoggingTicketRepository` vẫn là Decorator cho `ITicketRepository`, không phải lớp thực thi báo cáo.

### 4.2 API JSON trên main

`ReportsController` có policy `AdminOnly` và ba GET endpoint: `/api/reports/ticket-summary`, `/api/reports/top-machines` (query `limit`, từ 1 đến 100) và `/api/reports/overdue-tickets`. Controller gọi `ITicketReportQuery` và trả DTO qua `Ok(...)`, tức phản hồi JSON. Test endpoint hiện có ở `LabDesk.Tests/Integration/ReportsEndpointsTests.cs`.

### 4.3 CSV/exporter trên PR #61

PR #61 đang mở, branch `feature/kh-08-report-export`, HEAD `65203c2`; PR chưa merge vào `main`. Trên branch này, `ReportExporterResolver` chọn exporter theo `format`; có exporter JSON và CSV. CSV được xuất với content type UTF-8, có BOM để Excel nhận tiếng Việt, và `CsvReportExporter.Escape` thêm dấu nháy đơn cho giá trị bắt đầu bằng `=`, `+`, `-`, `@`, tab hoặc CR trước khi escape dấu phẩy, dấu nháy kép và xuống dòng. Test endpoint kiểm tra BOM, nội dung CSV sau BOM và các tiền tố nguy hiểm.

Vì PR #61 chưa merge, các exporter JSON/CSV và luồng tải file theo `format` là nội dung của branch PR #61, không phải trạng thái hiện tại của `main`. Trên `main`, các endpoint ở mục 4.2 trả JSON.

## 5. Câu hỏi vấn đáp tham khảo

Đây là bộ câu hỏi ôn tập được soạn theo phạm vi yêu cầu báo cáo, không phải danh sách chính thức của giảng viên hay nhóm. Tên “Nguyễn Triệu Khang” được nêu trong yêu cầu, nhưng repository không chứa nội dung vấn đáp gắn với cá nhân này.

### 5.1 Cơ sở dữ liệu và index

**Hỏi: Vì sao dự án dùng PostgreSQL, EF Core và Npgsql?**  
**Đáp:** PostgreSQL là hệ quản trị quan hệ; EF Core cung cấp ORM, LINQ và migration; Npgsql là provider để EF Core làm việc với PostgreSQL. Trong dự án, `AppDbContext` được cấu hình `UseNpgsql`, còn schema được theo dõi qua migration và model snapshot. Đây là mô tả code đã triển khai.

**Hỏi: Partial Unique Index giải quyết vấn đề gì?**  
**Đáp:** Unique index trên `(MachineId, Category)` có filter trạng thái mở chỉ cấm hai phiếu cùng loại đang mở cho một máy. Phiếu đã đóng không còn nằm trong tập áp dụng của index nên lịch sử được giữ mà không ngăn tạo phiếu mới. Dự án khai báo index này trong EF configuration và migration; schema test kiểm tra metadata và thử trường hợp vi phạm. Đây là phần đã triển khai.

**Hỏi: Vì sao có kiểm tra `ExistsOpenAsync` nếu database đã có unique index?**  
**Đáp:** Kiểm tra ở repository giúp trả phản hồi nghiệp vụ sớm, còn unique index là lớp đảm bảo toàn vẹn cuối cùng, đặc biệt khi nhiều request đồng thời vượt qua bước kiểm tra ứng dụng. Cả hai có mặt trong code.

### 5.2 EF Core, phân trang và Decorator

**Hỏi: `AsNoTracking` dùng để làm gì?**  
**Đáp:** Với truy vấn chỉ đọc, `AsNoTracking` yêu cầu EF Core không theo dõi entity trong change tracker, giảm công việc theo dõi khi không cần cập nhật entity. `TicketRepository.ListAsync` và một số truy vấn chỉ đọc dùng nó; truy vấn lấy ticket để sửa không dùng mặc định này. Đây là ứng dụng thực tế trong code.

**Hỏi: Phân trang đang được thực hiện như thế nào?**  
**Đáp:** Ticket được lọc và đếm trong database, sắp xếp ổn định có thêm `Id` làm tiêu chí phụ, sau đó dùng `Skip`/`Take`. Page bắt đầu từ 1, page size mặc định là 20 và tối đa 100 qua `PageRequest`; repository ticket áp dụng offset tương ứng. Đây là phần đã triển khai.

**Hỏi: Decorator trong `LoggingTicketRepository` có vai trò gì?**  
**Đáp:** Decorator bọc một `ITicketRepository`, chuyển tiếp lời gọi tới `TicketRepository` và ghi log thời lượng cùng trạng thái thành công/thất bại mà không phải nhét phần logging vào từng use case. Log không ghi giá trị dữ liệu trả về. Infrastructure đăng ký implementation bọc này scoped. Đây là phần đã triển khai; nó không liên quan tới Dapper.

### 5.3 DI scope và Dapper

**Hỏi: Vì sao `AppDbContext` và repository thường được đăng ký scoped?**  
**Đáp:** Mỗi request hoặc scope công việc nhận một instance dùng chung trong scope, phù hợp vòng đời `DbContext` và unit of work. Không nên giữ một DbContext scoped trong singleton/background service. `AppDbContext`, repositories và `ISlaPolicy` được đăng ký scoped trong Infrastructure. Phần worker overdue theo scope chỉ là kiến thức thiết kế vì worker chưa thấy trong code.

**Hỏi: Worker overdue dùng DI scope và `TimeProvider` thế nào?**

**Đáp:** `OverdueTicketMarker` tạo scope ở mỗi tick rồi resolve handler scoped. Handler lấy UTC qua `TimeProvider`, lấy candidates, gọi `MarkOverdue` và lưu nếu có ticket thay đổi. Đây là luồng đã triển khai trên main.

**Hỏi: Dapper là gì và parameterized query có tác dụng gì?**  
**Đáp:** Dapper là micro-ORM cho phép viết SQL trực tiếp và ánh xạ kết quả sang object. `DapperTicketReportQuery` trên main dùng parameter cho status và `@Limit`. API JSON có trên main; exporter CSV đang ở PR #61, chưa merge.

## 6. Tóm tắt mức độ xác minh

| Chủ đề | Trạng thái theo repository |
|---|---|
| PostgreSQL + EF Core + Npgsql, migration và snapshot | Đã triển khai; đối chiếu configuration, migration, context và snapshot. |
| SLA theo priority | Đã triển khai; có cấu hình, policy, DI và unit test. |
| Domain rule `MarkOverdue` | Đã triển khai; có unit test. |
| Truy vấn lấy overdue candidates | Đã triển khai trong `TicketRepository`. |
| Quét tự động qua `OverdueTicketMarker` / `MarkOverdueTicketsCommandHandler` | Đã triển khai trên main; chu kỳ một phút, có scope mỗi tick và lưu khi có ticket được đánh dấu. |
| Báo cáo Dapper | Đã triển khai trên main qua `DapperTicketReportQuery`; có test query. |
| API JSON | Đã triển khai trên main cho ticket summary, top machines và overdue tickets; chỉ Admin được gọi. |
| Xuất CSV và exporter theo format | Có trên branch PR #61; PR còn mở, chưa merge vào main. |

### Các nguồn code đã đối chiếu

- `LabDesk.Infrastructure/DependencyInjection.cs`, `Persistence/AppDbContext.cs` và `Persistence/Configurations/*.cs`.
- `LabDesk.Infrastructure/Persistence/Migrations/20261224073101_InitialCreate.cs`, `20261226161418_AddTicketComments.cs`, `20261228120012_Kh01BusinessTableNamesAndTicketIndexes.cs`, cùng `AppDbContextModelSnapshot.cs`.
- `LabDesk.Infrastructure/Sla/SlaOptions.cs`, `ConfiguredSlaPolicy.cs`, `LabDesk.Application/Tickets/ISlaPolicy.cs` và `LabDesk.API/appsettings.json`.
- `LabDesk.Domain/Entities/Ticket.cs`, `LabDesk.Infrastructure/Persistence/Repositories/TicketRepository.cs`, `LabDesk.Application/Tickets/TicketEvent.cs`.
- `LabDesk.Application/Tickets/MarkOverdueTicketsCommandHandler.cs`, `LabDesk.Infrastructure/Background/OverdueTicketMarker.cs` và `LabDesk.Infrastructure/DependencyInjection.cs`.
- `LabDesk.Infrastructure/Reports/DapperTicketReportQuery.cs`, `LabDesk.Application/Reports/ITicketReportQuery.cs` và `LabDesk.API/Controllers/ReportsController.cs`.
- `LabDesk.Tests/Infrastructure/AppDbContextSchemaTests.cs`, `ConfiguredSlaPolicyTests.cs`, `LabDesk.Tests/Domain/TicketTests.cs`, `LabDesk.Tests/Application/MarkOverdueTicketsCommandHandlerTests.cs`, `LabDesk.Tests/Infrastructure/DapperTicketReportQueryTests.cs` và `LabDesk.Tests/Integration/ReportsEndpointsTests.cs`.
- Trên branch PR #61: `CsvReportExporter.cs`, `JsonReportExporter.cs`, `ReportExporterResolver.cs` và test export; PR chưa merge vào main.
