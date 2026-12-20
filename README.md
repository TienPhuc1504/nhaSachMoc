# Nhà sách Mộc (`MVC_nhaSach`)

Ứng dụng nhà sách trực tuyến xây dựng bằng **ASP.NET Core MVC (.NET 10)**, **Entity Framework Core 10**, **SQL Server** và **ASP.NET Core Identity**. Dự án hỗ trợ đầy đủ quy trình mua sách, thanh toán trực tuyến (COD, PayPal, VNPAY), SEO, live chat, email marketing, bản đồ cửa hàng và khu vực quản trị.

## Chức năng chính

### Trải nghiệm cửa hàng & giao diện
- **Trang chủ & tủ sách 3D**: Kệ sách chữ U 3D tương tác bằng chuột ([bookshelf-3d.js](wwwroot/js/bookshelf-3d.js)) — rê chuột nhấc gáy sách để xem nhanh tóm tắt, nhấn **Xem chi tiết** để lật bìa trước chuyển cảnh sang trang chi tiết sách.
- **Chuyển động mượt**: Tích hợp **GSAP**, **ScrollTrigger**, **Lenis**, hệ thống hiện nội dung khi cuộn `[data-reveal]` và hiệu ứng chuyển nền tối tại khu vực cam kết.
- **Duyệt & tìm kiếm sách**: Hỗ trợ tìm tiếng Việt có dấu / không dấu, lọc theo danh mục và khoảng giá không tải lại trang, cùng hộp thoại tìm nhanh và xem nhanh (`<dialog>`).
- **Giỏ hàng AJAX**: Lưu theo session (khách) và cơ sở dữ liệu (người dùng đăng nhập), hiệu ứng bay sản phẩm vào giỏ, tự động cập nhật khi bấm `+`/`−` và hoạt ảnh trượt mượt khi xóa sách.

### Tài khoản, sổ địa chỉ & đơn hàng
- Đăng ký, đăng nhập, phân quyền `Admin` / `Customer`.
- Trang hồ sơ cá nhân và **sổ nhiều địa chỉ giao hàng** (tối đa `10` địa chỉ mỗi tài khoản, đặt mặc định, chọn nhanh hoặc lưu địa chỉ mới ngay tại trang thanh toán).
- Theo dõi lịch sử, chi tiết đơn hàng và hủy đơn khi còn ở trạng thái chờ xác nhận.

### Thanh toán trực tuyến
- **COD** (thanh toán khi nhận hàng).
- **PayPal Sandbox** (REST API, tự động quy đổi VND sang USD theo `PaypalOptions:VndPerUsdRate`).
- **VNPAY Sandbox** (tạo URL thanh toán và xác thực chữ ký HMAC khi quay về).

### SEO & tích hợp bên thứ ba
- **SEO On-page**: URL friendly theo slug tiếng Việt (`/sach/{slug}`), thẻ meta **Open Graph / Twitter Card / Canonical**, dữ liệu có cấu trúc **JSON-LD**, cùng `/robots.txt` và `/sitemap.xml` sinh tự động qua `SeoController`.
- **Live chat**: Tích hợp **Tawk.to** (`SiteIntegrations:TawkTo`), tự động gắn thông tin người dùng đã đăng nhập; có cấu hình dự phòng cho `FacebookChat`.
- **Email marketing**: Form đăng ký nhận bản tin tại footer gọi qua `NewsletterController` và `MailChimpService` (AJAX, có trường honeypot chống bot).
- **Bản đồ cửa hàng**: Nhúng **Google Maps** bằng `<iframe>` (không cần API key) tại trang Giới thiệu (`/Home/About`), kèm nút mở trực tiếp Google Maps và nút sao chép địa chỉ (`command="--copy"`).

### Khu vực quản trị (`Areas/Admin`)
- Dashboard thống kê trực quan.
- Quản lý sách, danh mục, đơn hàng, người dùng/phân quyền và ảnh nền thành viên nhóm LXM.

## Thành viên thực hiện (Nhóm LXM)

| STT | Họ và tên | MSSV |
|---|---|---|
| 01 | Vũ Tiến Phúc | `2200010269` |
| 02 | Võ Ngọc Thắng | `2311553022` |

## Công nghệ sử dụng

- **Backend**: .NET 10, ASP.NET Core MVC, Entity Framework Core 10 (Code First + Migrations), SQL Server / SQL Server LocalDB, ASP.NET Core Identity
- **Frontend**: Razor Views, CSS & JavaScript thuần, **GSAP** + **ScrollTrigger**, **Lenis**, jQuery / jQuery Validation
- **Tích hợp**: PayPal REST API, VNPAY, Tawk.to, MailChimp, Google Maps Embed

## Chạy project sau khi clone

### 1. Yêu cầu
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- SQL Server Express LocalDB (cài kèm Visual Studio) hoặc một SQL Server khác

### 2. Clone và khôi phục package

```powershell
git clone https://github.com/TienPhuc1504/nhaSachMoc.git
cd nhaSachMoc
dotnet restore
```

### 3. Cấu hình User Secrets

Các lệnh dưới đây chỉ lưu cấu hình cục bộ trên máy phát triển (`UserSecretsId: mvc-nhasach-2026-development`), không ghi vào Git:

```powershell
# Mật khẩu tài khoản demo (bắt buộc cho seed lần đầu)
dotnet user-secrets set "AdminSeed:Password" "NhaSach@2026"
dotnet user-secrets set "CustomerSeed:Password" "Customer@2026"

# Tùy chọn: đổi connection string nếu không dùng LocalDB
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=TEN_SERVER;Database=MVCNhaSach;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"

# Tùy chọn: bật thanh toán PayPal Sandbox
dotnet user-secrets set "PaypalOptions:ClientId" "<YOUR_PAYPAL_CLIENT_ID>"
dotnet user-secrets set "PaypalOptions:ClientSecret" "<YOUR_PAYPAL_CLIENT_SECRET>"

# Tùy chọn: bật thanh toán VNPAY Sandbox
dotnet user-secrets set "VnPay:TmnCode" "<YOUR_VNPAY_TMN_CODE>"
dotnet user-secrets set "VnPay:HashSecret" "<YOUR_VNPAY_HASH_SECRET>"
```

### 4. Chạy ứng dụng

```powershell
dotnet run
```

Mở `http://localhost:5241` (profile `https`: `https://localhost:7204`). Lần chạy đầu, ứng dụng tự động:

1. Tạo database `MVCNhaSach` nếu chưa tồn tại.
2. Áp dụng toàn bộ EF Core migrations.
3. Khởi tạo role và tài khoản demo đã cấu hình.
4. Thêm dữ liệu mẫu idempotent (danh mục, sách, thành viên nhóm LXM, đơn hàng mẫu).

| Vai trò | Tài khoản | Mật khẩu demo |
|---|---|---|
| Admin | `admin@nhasach.local` | `NhaSach@2026` |
| Customer | `customer@nhasach.local` | `Customer@2026` |

## Cấu hình tích hợp (`appsettings.json` / User Secrets)

| Nhóm cấu hình | Khóa chính | Ghi chú |
|---|---|---|
| Database | `ConnectionStrings:DefaultConnection` | Mặc định dùng `(localdb)\mssqllocaldb`, DB `MVCNhaSach` |
| PayPal | `PaypalOptions:Mode`, `ClientId`, `ClientSecret`, `Currency`, `VndPerUsdRate` | Mặc định `Sandbox`, `USD`, tỷ giá `25000` |
| VNPAY | `VnPay:TmnCode`, `HashSecret`, `BaseUrl`, `Version`, `Command`, `CurrCode`, `Locale`, `PaymentBackReturnUrl` | Mặc định sandbox `2.1.0`, `VND`, `vn` |
| Tawk.to | `SiteIntegrations:TawkTo:PropertyId`, `WidgetId` | Tự động hiển thị widget khi đủ cả 2 giá trị |
| MailChimp | `SiteIntegrations:MailChimp:FormActionUrl`, `HoneypotFieldName` | Bật form đăng ký bản tin ở footer |
| Facebook Chat | `SiteIntegrations:FacebookChat:PageUrl`, `MessengerUrl`, `Label` | Cấu hình mở rộng (hiện để trống) |

## Một số đường dẫn chính

- `/` — Trang chủ (Hero, chủ đề tuyển chọn, tủ sách nổi bật 3D, cam kết, sách mới)
- `/Books` — Danh mục, tìm kiếm & lọc sách
- `/sach/{slug}` — Chi tiết sách (URL friendly kèm Open Graph / JSON-LD)
- `/Home/About` — Giới thiệu nhóm LXM & bản đồ Google Maps cửa hàng
- `/Cart` — Giỏ hàng
- `/Account/Profile` & `/Account/Addresses` — Hồ sơ cá nhân & sổ địa chỉ giao hàng
- `/Orders` — Lịch sử đơn hàng & thanh toán
- `/Admin` — Khu vực quản trị
- `/robots.txt` & `/sitemap.xml` — Tệp phục vụ SEO

## Cấu trúc project

```text
Areas/Admin/       Khu vực quản trị (Dashboard, Books, Categories, Orders, TeamMembers, Users)
Controllers/       Controller phía khách hàng (Home, Books, Cart, Orders, Account, Newsletter, Seo)
Data/              ApplicationDbContext, Migrations và seed dữ liệu mẫu
Extensions/        Hàm mở rộng enum và xử lý chuỗi tiếng Việt (slug, tìm không dấu)
Models/            Entity và thư mục Enums (OrderStatus, PaymentMethod, PaymentStatus)
Services/          Giỏ hàng, đơn hàng, địa chỉ giao hàng, ảnh upload, PayPal, VNPAY, MailChimp
ViewComponents/    Menu danh mục và tóm tắt giỏ hàng
ViewModels/        ViewModel cho giao diện khách hàng
Views/             Razor views
wwwroot/           CSS, JS (site.js, bookshelf-3d.js, admin.js), thư viện (GSAP, Lenis, jQuery) và assets
```

## Migrations & phát triển

Ứng dụng tự chạy migration khi khởi động. Khi thay đổi model, tạo migration mới bằng:

```powershell
dotnet ef migrations add TenMigration
```

## Lưu ý bảo mật

- Không commit mật khẩu, PayPal/VNPAY secret, User Secrets, file database hoặc cấu hình production lên Git.
- Các file sinh bởi Visual Studio và thư mục `bin`/`obj` đã được loại khỏi Git.
- Ảnh do Admin tải lên được lưu ngoài source tại `%LOCALAPPDATA%\MVC_nhaSach\uploads` để không ảnh hưởng Hot Reload.
- Khi triển khai thực tế, sử dụng secret manager của môi trường host để cấu hình connection string và khóa API.
