# Câu hỏi vấn đáp tham khảo KH-09

> Bộ câu hỏi này được soạn để ôn tập theo `docs/kh-09-report.md` và code hiện có. Đây không phải danh sách chính thức của giảng viên hay nhóm. Mỗi câu có nhãn để phân biệt nội dung đã triển khai với kiến thức giải thích.

**Nhãn:** `Đã triển khai` mô tả chức năng hoặc cấu hình tìm thấy trong repository. `Kiến thức tham khảo` là giải thích khái niệm, ví dụ hoặc phương án chưa có trong code.

## A. Thiết kế cơ sở dữ liệu

### 1. Vì sao dự án dùng PostgreSQL, EF Core và Npgsql?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** PostgreSQL là hệ quản trị cơ sở dữ liệu quan hệ. EF Core ánh xạ entity, hỗ trợ truy vấn LINQ và quản lý schema bằng migration. Npgsql là provider giúp EF Core kết nối PostgreSQL. Trong dự án, `AppDbContext` được cấu hình bằng `UseNpgsql`.

**Ví dụ:** Khi thêm một thay đổi schema, EF Core migration ghi lại thay đổi để có thể áp dụng có kiểm soát vào database.

### 2. Các bảng nghiệp vụ chính liên kết với nhau như thế nào?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** `machines.LabId` tham chiếu `labs.Id`; `tickets.MachineId` tham chiếu `machines.Id`; `ticket_histories.TicketId` và `TicketComments.TicketId` tham chiếu `tickets.Id`. Các bảng nghiệp vụ này dùng `Id` kiểu `Guid` làm khóa chính. Cấu hình hiện tại không khai báo FK từ `ReporterId`, `AssigneeId`, `ActorId` hoặc `AuthorId` tới bảng Identity.

**Ví dụ:** Một lab có nhiều máy, một máy có nhiều ticket, và một ticket có thể có nhiều dòng lịch sử cùng bình luận.

### 3. Migration và model snapshot có vai trò gì?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** Migration mô tả các bước thay đổi schema theo thời gian. `AppDbContextModelSnapshot` lưu mô hình EF Core hiện tại để công cụ migration so sánh khi tạo thay đổi tiếp theo. Snapshot không phải bản sao trực tiếp của database đang chạy.

**Ví dụ:** Migration KH-01 đổi một số tên bảng nghiệp vụ sang chữ thường và thêm index cho ticket; snapshot phản ánh mô hình sau thay đổi đó.

## B. Partial Unique Index và tính toàn vẹn dữ liệu

### 4. Partial Unique Index trong dự án giải quyết vấn đề gì?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** Index unique trên `(MachineId, Category)` có filter theo trạng thái mở. Nó ngăn một máy có hai ticket đang mở cùng loại sự cố, nhưng không cấm lưu nhiều ticket lịch sử đã đóng hoặc đã giải quyết.

**Ví dụ:** Nếu máy A đã có ticket `Hardware` ở trạng thái `InProgress`, database từ chối một ticket `Hardware` đang mở thứ hai trên máy A.

### 5. Filter của index áp dụng cho những trạng thái nào?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** Filter là `Status IN ('New', 'Assigned', 'InProgress')`. Chỉ các dòng có một trong ba trạng thái đó tham gia kiểm tra unique. Ticket `Resolved`, `Closed`, `Rejected` hoặc `Cancelled` không thuộc filter này.

**Ví dụ:** Sau khi ticket được giải quyết, một ticket mới cùng máy và category có thể được tạo mà không vi phạm index.

### 6. Vì sao vừa gọi `ExistsOpenAsync` vừa cần unique index ở database?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** `ExistsOpenAsync` kiểm tra trước để ứng dụng có thể trả phản hồi nghiệp vụ sớm. Nhưng hai request đồng thời vẫn có thể cùng kiểm tra trước khi bên nào lưu dữ liệu. Unique index là lớp bảo vệ cuối cùng để database không nhận dữ liệu trùng.

**Ví dụ:** Nếu hai request cùng tạo ticket `Network` cho một máy, cả hai có thể thấy chưa có ticket; khi lưu, unique index chỉ cho một request thành công.

## C. SLA và đánh dấu quá hạn

### 7. SLA mặc định của từng mức ưu tiên là bao nhiêu?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** `Critical` là 4 giờ, `High` là 24 giờ, `Normal` là 72 giờ và `Low` là 168 giờ. Đây là giá trị mặc định trong `SlaOptions` và cấu hình `Sla`; cấu hình yêu cầu các giá trị đều dương.

### 8. `ISlaPolicy` và `ConfiguredSlaPolicy` tính hạn xử lý ra sao?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** `ISlaPolicy` định nghĩa phép tính hạn. `ConfiguredSlaPolicy` chọn số giờ theo priority rồi cộng vào thời điểm đầu vào: `fromUtc.AddHours(hours)`. Lúc tạo ticket, handler truyền thời điểm UTC từ `TimeProvider` và lưu kết quả vào `DueAtUtc`.

**Ví dụ:** Với `Normal` và thời điểm tạo lúc 10:00 UTC, hạn mặc định là 72 giờ sau, tức 10:00 UTC sau ba ngày.

### 9. `Ticket.MarkOverdue` đánh dấu ticket trong điều kiện nào?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** Ticket phải đang mở, chưa được đánh dấu trễ và `nowUtc` phải lớn hơn `DueAtUtc`. Khi thỏa điều kiện, method đặt `IsOverdue = true`, gán `OverdueAtUtc = nowUtc` và trả về `true`. Nếu chưa qua hạn, đã trễ hoặc không còn mở thì trả về `false`.

**Ví dụ:** Ticket đến đúng thời điểm hạn chưa bị đánh dấu vì điều kiện là `nowUtc > DueAtUtc`, không phải bằng hạn.

### 10. Code tự quét và đánh dấu tất cả ticket quá hạn chưa?

**Trạng thái:** Domain method và truy vấn candidates đã triển khai; worker tự động chưa có.

**Trả lời mẫu:** `TicketRepository.GetOverdueCandidatesAsync` chỉ truy vấn ticket đang mở, chưa đánh dấu và có `DueAtUtc < nowUtc`, rồi sắp theo hạn và ID. Method này không tự gọi `MarkOverdue` hay lưu thay đổi. Trong repository chưa tìm thấy `OverdueTicketMarker`, `MarkOverdueTicketsCommandHandler` hoặc hosted service/job tự động quét.

**Ví dụ:** Có thể dùng truy vấn để lấy danh sách cần xử lý, nhưng muốn tự động đánh dấu định kỳ thì cần thêm worker/handler và luồng lưu dữ liệu; phần đó hiện chưa được triển khai.

## D. Repository, Dapper và kiến trúc

### 11. `AsNoTracking` có tác dụng gì và dự án dùng ở đâu?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** `AsNoTracking` yêu cầu EF Core không đưa entity truy vấn vào change tracker. Nó phù hợp với dữ liệu chỉ đọc vì tránh chi phí theo dõi khi không cần cập nhật entity. `TicketRepository.ListAsync` và một số truy vấn chỉ đọc có dùng nó.

### 12. Phân trang ticket được thực hiện như thế nào?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** Repository áp dụng bộ lọc và đếm tổng số dòng trong database, sắp xếp có `Id` làm tiêu chí phụ ổn định, rồi dùng `Skip` và `Take` lấy trang. `PageRequest` bắt đầu từ trang 1, mặc định 20 dòng và giới hạn tối đa 100 dòng mỗi trang.

**Ví dụ:** Trang 2 với 20 dòng mỗi trang bỏ qua 20 dòng đầu rồi lấy tối đa 20 dòng tiếp theo.

### 13. `LoggingTicketRepository` dùng Decorator để làm gì?

**Trạng thái:** Đã triển khai.

**Trả lời mẫu:** Đây là Decorator bọc `ITicketRepository`, chuyển tiếp lời gọi tới repository thật và ghi log thời lượng cùng trạng thái thành công hoặc thất bại. Nó giúp thêm logging mà không đưa phần ghi log vào từng use case. Log hiện tại không ghi giá trị dữ liệu trả về.

### 14. Dapper và parameterized query là gì? Dự án đã có báo cáo Dapper production chưa?

**Trạng thái:** Dapper trong dự án chưa được triển khai; phần giải thích parameterized query là kiến thức tham khảo.

**Trả lời mẫu:** Dapper là micro-ORM cho phép viết SQL trực tiếp và ánh xạ kết quả sang object. Parameterized query truyền giá trị riêng với câu SQL, tránh ghép dữ liệu đầu vào thành cú pháp truy vấn. Qua kiểm tra project và source hiện tại, chưa tìm thấy package hoặc code báo cáo Dapper production. File `scripts/kh07_postgres_fixture.sql` là fixture KH-07, không phải chức năng báo cáo được tích hợp vào API.

**Ví dụ tham khảo:** `WHERE "CreatedAtUtc" >= @FromUtc` với tham số `FromUtc` truyền riêng là cách dùng parameter; không nối chuỗi ngày do người dùng nhập vào SQL. Ví dụ này giải thích khái niệm, không phải code hiện hành của LabDesk.

## Nguồn đối chiếu

- `docs/kh-09-report.md`.
- `LabDesk.Infrastructure/Persistence/AppDbContext.cs` và `Persistence/Configurations/`.
- `LabDesk.Infrastructure/Persistence/Migrations/` và `AppDbContextModelSnapshot.cs`.
- `LabDesk.Infrastructure/Sla/SlaOptions.cs`, `ConfiguredSlaPolicy.cs`, `LabDesk.Application/Tickets/ISlaPolicy.cs`.
- `LabDesk.Domain/Entities/Ticket.cs`, `LabDesk.Infrastructure/Persistence/Repositories/TicketRepository.cs`, `LoggingTicketRepository.cs`.
- `LabDesk.Tests/Infrastructure/AppDbContextSchemaTests.cs`, `ConfiguredSlaPolicyTests.cs`, `LabDesk.Tests/Domain/TicketTests.cs`.
