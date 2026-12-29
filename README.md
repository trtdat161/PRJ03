# PRJ03 - Library Management System

Ứng dụng quản lý thư viện gồm giao diện web, ASP.NET Core Web API và SQL Server. Tài liệu này mô tả trạng thái source hiện tại, cách chạy local bằng Docker Compose và một phương án triển khai Azure để trả lời phần kiến trúc trong đề thi. Phương án Azure bên dưới **chưa được triển khai hoặc kiểm chứng trên Azure**.

## Chức năng

| Phạm vi | Chức năng hiện có |
|---|---|
| Đăng nhập và phân quyền | Đăng nhập cấp JWT; API yêu cầu role `Librarian` hoặc `Member` tùy endpoint. |
| Danh mục | Librarian xem, tạo, sửa và xóa danh mục. Không xóa danh mục đang được sách tham chiếu. |
| Đầu sách | Người dùng đã đăng nhập tìm kiếm/đọc; Librarian tạo, sửa và xóa đầu sách. Không xóa sách đã có lượt mượn. |
| Tìm kiếm | Từ khóa khớp tên sách hoặc tác giả; lọc theo danh mục và tình trạng `available`/`unavailable`; phân trang. |
| Mượn/trả | Librarian ghi mượn và ghi nhận trả. Hạn trả là ngày mượn cộng 14 ngày. |
| Lịch sử và thống kê | Member chỉ đọc lịch sử của mình; Librarian xem lượt mượn và thống kê lượt chưa trả theo đầu sách. Lượt quá hạn vẫn được tính là đang mượn. |

### Quy tắc nghiệp vụ chính

- Chỉ mượn khi còn bản khả dụng; mượn thành công giảm một bản.
- Một Member có tối đa 3 lượt chưa trả. Lượt đã trả không tính vào giới hạn.
- Chỉ lượt `Borrowed` mới được trả; trả thành công chuyển sang `Returned` và phục hồi một bản.
- Ngày hiện tại phải sau ngày đến hạn mới được xem là quá hạn; đúng ngày đến hạn vẫn trong hạn.
- Dữ liệu sai trả 400, tài nguyên không tồn tại trả 404, vi phạm nghiệp vụ/trùng tên trả 4xx phù hợp. Middleware trả thông báo chung cho lỗi không dự kiến.

## Thành phần và luồng hoạt động local

```text
Browser
  └─ HTTP :3000 ─> Nginx frontend
                    ├─ /       ─> HTML/CSS/JavaScript
                    └─ /api/*  ─> ASP.NET Core Web API :8080
                                    ├─ JWT authentication và role authorization
                                    ├─ Controllers → Services → business rules
                                    └─ EF Core 8 → SQL Server :1433
```

- **Frontend:** HTML, CSS và JavaScript tĩnh; Nginx phục vụ file và proxy `/api/` tới service `api` trên mạng Compose.
- **Backend:** ASP.NET Core Web API trên .NET 10. Controller nhận request, kiểm quyền và gọi service nghiệp vụ.
- **EF Core:** EF Core 8 với SQL Server provider; `LibraryDbContext` ánh xạ bốn bảng nghiệp vụ `Users`, `Categories`, `Books`, `Loans`. Quan hệ một-nhiều gồm Category–Books, Book–Loans và User/Member–Loans.
- **JWT:** API xác thực JWT và kiểm role. Password được băm/kiểm bằng `PasswordHasher<User>`.
- **SQL Server:** SQL Server 2022 trong Compose; API áp dụng EF migrations khi khởi động và seed tài khoản demo nếu chưa tồn tại.
- **Docker:** Dockerfile API dùng SDK 10.0 để publish và ASP.NET 10.0 để chạy; Dockerfile frontend dùng Nginx Alpine. Compose điều phối ba service `sqlserver`, `api`, `frontend`.

## API và quyền truy cập

Swagger được bật khi `ASPNETCORE_ENVIRONMENT=Development` (đang là cấu hình Compose hiện tại): <http://localhost:8080/swagger>.

| Method và route | Quyền | Mục đích |
|---|---|---|
| `POST /api/auth/login` | Anonymous | Đăng nhập, nhận JWT. |
| `GET /api/categories` | Librarian | Đọc danh mục. |
| `POST /api/categories` | Librarian | Tạo danh mục. |
| `PUT /api/categories/{id}` | Librarian | Sửa danh mục. |
| `DELETE /api/categories/{id}` | Librarian | Xóa danh mục chưa được sách tham chiếu. |
| `GET /api/books?keyword=&categoryId=&availability=&page=1&pageSize=10` | Librarian, Member | Tìm kiếm, lọc và phân trang. `availability` nhận `available` hoặc `unavailable`. |
| `GET /api/books/{id}` | Librarian, Member | Đọc một đầu sách. |
| `POST /api/books` | Librarian | Tạo đầu sách. |
| `PUT /api/books/{id}` | Librarian | Sửa đầu sách. |
| `DELETE /api/books/{id}` | Librarian | Xóa sách chưa có lượt mượn. |
| `POST /api/loans` | Librarian | Ghi mượn. |
| `POST /api/loans/{id}/return` | Librarian | Ghi nhận trả. |
| `GET /api/loans` | Librarian | Xem các lượt mượn. |
| `GET /api/loans/stats` | Librarian | Thống kê lượt đang mượn theo đầu sách. |
| `GET /api/loans/me` | Member | Xem lịch sử và hạn trả của chính Member từ claim JWT. |
| `GET /api/users/members` | Librarian | Lấy danh sách Member để ghi mượn. |

## Chạy bằng Docker Compose

Yêu cầu Docker Engine và Docker Compose plugin. Chạy từ thư mục gốc repository:

1. Tạo `.env` từ template nếu chưa có; thay các giá trị phát triển bằng giá trị riêng, đủ mạnh. `JWT_KEY` cần tối thiểu 32 ký tự/byte phù hợp với HS256.

   ```bash
   if [ ! -f .env ]; then cp .env-example .env; fi
   ```

2. Xác thực cấu hình và build/khởi chạy:

   ```bash
   docker compose config -q
   docker compose up --build -d
   docker compose ps
   ```

3. Mở giao diện <http://localhost:3000>. API chạy tại <http://localhost:8080>; Swagger tại <http://localhost:8080/swagger>.

4. Xem log:

   ```bash
   docker compose logs -f sqlserver api frontend
   ```

Tài khoản seed local:

| Role | Username | Password |
|---|---|---|
| Librarian | `librarian` | `Librarian123!` |
| Member | `member` | `Member123!` |
| Member | `member2` | `Member2123!` |

Đề yêu cầu ít nhất một tài khoản mỗi role; source hiện seed một Librarian và hai Member. Đây là tài khoản demo, không dùng các mật khẩu này trong môi trường chia sẻ/production.

**Lưu ý database:** `docker-compose.yml` hiện không khai báo volume cho SQL Server. Database nằm trong writable layer của container SQL. `docker compose stop` giữ container và dữ liệu; `docker compose down` xóa container nên có thể làm mất database. Compose cũng có thể recreate SQL container khi cấu hình service thay đổi. Trước khi chạy thao tác có thể recreate container, cần backup hoặc bảo toàn container/database hiện tại. Không dùng `down`/`down -v` nếu cần giữ dữ liệu. Chưa có cấu hình backup hoặc persistent volume trong source hiện tại.

### Kiểm tra nhanh

- Đăng nhập bằng một tài khoản demo trên giao diện.
- Librarian có thể mở quản lý thể loại, đầu sách, mượn/trả và thống kê; Member chỉ xem danh mục sách và lịch sử của mình.
- Có thể dùng Swagger hoặc gọi API trực tiếp để đối chiếu 401 khi thiếu token và 403 khi đúng token nhưng sai role.
- Với test CRUD, dùng tên/thông tin riêng cho lần chạy; kiểm tra lại qua GET trước khi xóa dữ liệu thử nghiệm.

## Build và test không cài .NET SDK trên host

Lệnh dưới đây dùng image SDK chính thức, mount source hiện tại và restore/build/test toàn bộ solution. Chạy từ thư mục gốc repository:

```bash
docker run --rm \
  -e HOME=/tmp/dotnet-home \
  -e DOTNET_CLI_HOME=/tmp/dotnet-home \
  -e NUGET_PACKAGES=/tmp/nuget \
  -v "$PWD:/src" \
  -w /src \
  mcr.microsoft.com/dotnet/sdk:10.0 \
  sh -c 'dotnet restore PRJ03.slnx &&
    dotnet build PRJ03.slnx -c Release --no-restore &&
    dotnet test PRJ03.slnx -c Release --no-restore --no-build &&
    dotnet test tests/PRJ03.Api.Tests/PRJ03.Api.Tests.csproj -c Release --no-restore --no-build --filter "FullyQualifiedName~PRJ03.Api.Tests.LibraryTests" &&
    dotnet test tests/PRJ03.Api.Tests/PRJ03.Api.Tests.csproj -c Release --no-restore --no-build --filter "FullyQualifiedName~PRJ03.Api.Tests.LibraryApiIntegrationTests"'
```

### Kết quả đã thực thi

Kết quả ghi nhận ngày 2026-12-29, sau khi sửa setup seed Librarian trong hai Category integration tests:

- Restore và Release build toàn solution: **thành công**, 0 warning, 0 error.
- Toàn bộ test: **14 passed, 0 failed, 0 skipped**.
- Unit tests (`LibraryTests`): **8 passed, 0 failed, 0 skipped**.
- Integration tests (`LibraryApiIntegrationTests`): **6 passed, 0 failed, 0 skipped**. Các integration tests dùng EF Core InMemory database.
- Docker image build cho API và frontend: thành công.
- 31 HTTP assertions đã chạy với Compose API kết nối SQL Server: xác thực/role, category CRUD và validation, book CRUD và validation, tìm kiếm, loan/history/stats endpoint và các lỗi 4xx. Category/book thử nghiệm được đọc lại qua API để kiểm persistence rồi dọn sau test.
- Đã xác nhận login trên frontend và proxy Nginx tới API. Luồng borrow/return thành công được kiểm tra bởi integration test dùng InMemory; **chưa chạy luồng ghi mượn/trả thành công trực tiếp trên SQL Server Compose**.

## Kiến trúc Azure đề xuất (chưa triển khai)

Đề yêu cầu giải thích luồng từ frontend tới dữ liệu, nơi host API, lựa chọn thay SQL Server local, cấu hình/secret, giám sát, mở rộng và điều chỉ kiểm chứng được trên Azure. Phương án dưới đây là đề xuất phù hợp với các container hiện có, không phải kết quả deployment:

```text
Browser
  └─ HTTPS ─> Azure Container Apps: frontend (Nginx, public ingress)
                └─ /api/* ─> Azure Container Apps: API (internal ingress)
                               └─ EF Core ─> Azure SQL Database

Container images: Azure Container Registry
Secrets: Azure Key Vault + managed identity
Logs/metrics: Azure Monitor + Application Insights / Log Analytics
```

- **AZ-01 — request flow:** thao tác browser tới Nginx frontend; Nginx chuyển `/api/*` tới API. API xác thực JWT/role, controller gọi service thực thi quy tắc, EF Core truy vấn/ghi SQL. API có thể host dạng container trên Azure Container Apps; SQL Server local có thể thay bằng Azure SQL Database để dùng dịch vụ relational được quản lý. Hai lựa chọn này là đề xuất, chưa được deploy.
- **AZ-02 — cấu hình và secret:** cấu hình không nhạy cảm đặt trong cấu hình ứng dụng/Container Apps; connection string, JWT signing key và credential lấy từ Azure Key Vault qua managed identity. Không đưa secret vào image hoặc repository. Compose hiện tại dùng `.env` cho local, không phải giải pháp quản lý secret production.
- **AZ-02 — lỗi, hiệu năng và mở rộng:** khi triển khai, dùng Azure Monitor/Application Insights và Log Analytics để tập trung log, metric, trace; hiện source có `ILogger` cho một số lỗi/từ chối nhưng chưa cấu hình Azure telemetry. Khi tải tăng, có thể scale out API Container Apps và tăng tier Azure SQL Database theo metric. Frontend tĩnh có thể scale độc lập.
- **AZ-02 / AZ-03 — chỉ xác minh được khi chạy trên Azure:** DNS/ingress và TLS thực tế, managed identity/Key Vault, firewall/network tới Azure SQL, log/metric/alert, hành vi scale, độ trễ, tính sẵn sàng và chi phí. Chưa có kết quả đo hoặc deployment Azure trong project hiện tại.

Khi chuyển Compose sang Azure Container Apps, endpoint Nginx `proxy_pass` hiện trỏ `http://api:8080`; cần cấu hình lại theo DNS nội bộ của API Container App và kiểm tra kết nối trong environment Azure. Đây là thay đổi triển khai chưa thực hiện, không phải cấu hình Azure hiện có.

## Phần chưa được xác nhận

- Chưa có deployment Azure hoặc số liệu hiệu năng/scale trên Azure.
- Chưa có integration test dùng SQL Server thật cho luồng borrow/return; test hiện tại dùng InMemory.
- Compose hiện không có persistent volume/backup cho database.
- Chưa kiểm thử đồng thời hai request tạo cùng tên category; unique index bảo vệ dữ liệu nhưng xử lý HTTP của lỗi constraint đồng thời chưa được xác nhận.
