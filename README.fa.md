<div align="center">

# CloudVault

**پلتفرم حرفه‌ای مدیریت فایل با رویکرد Object Storage، ساخته شده با ASP.NET Core (.NET 10)، SQL Server و React.**

[English](README.md) • [فارسی](README.fa.md)

</div>

---

## معرفی پروژه

**CloudVault** بر پایه تفکیک کامل **متادیتا** از **محتوای باینری فایل** (الگوی **Object Storage**) طراحی و پیاده‌سازی شده است:

- متادیتای فایل‌ها (نام اصلی، نوع، حجم، Checksum، مالک، سلسله‌مراتب پوشه‌ها، تاریخ‌ها و قوانین اشتراک‌گذاری) در **Microsoft SQL Server** ذخیره می‌شود.
- محتوای واقعی فایل‌ها به‌صورت **استریمی** و با نام فیزیکی تصادفی (`{guid}.bin`) و یک کلید نسبی (**`StorageKey`** با قالب `{ownerId}/{yyyy}/{MM}/{storedName}`) خارج از مسیر وب‌اپ ذخیره می‌شود.
- لایه `Application` فقط به انتزاع **`IFileStorage`** وابسته است؛ بنابراین می‌توان بدون تغییر منطق کسب‌وکار، ذخیره‌ساز لوکال (`LocalFileStorage`) را به **Amazon S3** یا **MinIO** تغییر داد.

---

## تصاویر محیط کاربری

| داشبورد (حالت روشن) | داشبورد (حالت تیره) |
| :---: | :---: |
| ![Dashboard Light](docs/screenshots/01-dashboard-light.png) | ![Dashboard Dark](docs/screenshots/02-dashboard-dark.png) |

| مرورگر فایل (File Explorer) | پیش‌نمایش PDF و Checksum |
| :---: | :---: |
| ![File Explorer](docs/screenshots/03-file-explorer-light.png) | ![PDF Preview](docs/screenshots/04-pdf-preview-dark.png) |

---

## معماری سیستم

پروژه از الگوی **Clean Architecture** پیروی می‌کند و مرز وابستگی لایه‌ها با تست‌های خودکار معماری تضمین شده است:

```mermaid
flowchart LR
    API["CloudVault.Api<br/>(Controllers, Middleware, Swagger)"]
    APP["CloudVault.Application<br/>(Use Cases, DTOs, Validators, IFileStorage)"]
    DOM["CloudVault.Domain<br/>(Entities, Value Objects, Rules, Exceptions)"]
    INFRA["CloudVault.Infrastructure<br/>(EF Core, Identity, JWT, LocalFileStorage)"]
    CLIENT["cloudvault-client<br/>(React 19 + TS + Vite)"]

    CLIENT -->|REST + JWT| API
    API --> APP
    API --> INFRA
    INFRA --> APP
    APP --> DOM
```

```text
CloudVault/
├── CloudVault.sln
├── global.json                       # تثبیت نسخه .NET 10 SDK
├── Directory.Build.props             # تنظیمات مشترک کامپایلر و آنالایزر
├── Directory.Packages.props          # مدیریت متمرکز نسخه‌های NuGet
├── LICENSE
├── README.md                         # مستندات انگلیسی
├── README.fa.md                      # مستندات فارسی
├── docs/
│   ├── database-design.md            # نمودار ER، ایندکس‌ها، محدودیت‌ها و رفتار Delete
│   ├── api-reference.md              # مرجع کامل REST APIها (v1)
│   ├── deployment.md                 # راهنمای استقرار روی Linux / Nginx
│   └── screenshots/
├── src/
│   ├── CloudVault.Domain/            # بدون وابستگی بیرونی
│   ├── CloudVault.Application/       # قراردادها، DTOها، FluentValidation و IFileStorage
│   ├── CloudVault.Infrastructure/    # EF Core، SQL Server، Identity، JWT، Storage و Jobs
│   └── CloudVault.Api/               # کنترلرهای نازک، Middleware، Rate Limiting و Swagger
├── tests/
│   ├── CloudVault.Tests/             # تست‌های واحد، دامنه، ذخیره‌سازی و معماری
│   └── CloudVault.IntegrationTests/  # تست‌های یکپارچه‌سازی واقعی روی SQL Server
└── cloudvault-client/                # فرانت‌اند مستقل React + TypeScript + Tailwind
```

---

## قابلیت‌های کلیدی

### ذخیره‌سازی و پردازش فایل
- **انتزاع `IFileStorage` به سبک Object Storage:** بدون ذخیره مسیر فیزیکی در دیتابیس؛ فقط `StorageKey` نسبی ثبت می‌شود.
- **آپلود و دانلود کاملاً استریمی:** بدون بارگذاری کل فایل در حافظه؛ استفاده از `ArrayPool<byte>` (بافر ۸۰ کیلوبایتی) و محاسبه هم‌زمان **SHA-256**.
- **ذخیره اتمی و پاک‌سازی امن:** نوشتن در پوشه موقت `.temp/`، کنترل سقف حجم در حین جریان و حذف خودکار فایل موقت یا فایل ذخیره‌شده در صورت لغو یا خطای دیتابیس.
- **اعتبارسنجی سمت سرور:** لیست مجاز پسوندها، بررسی **Magic Bytes** (مسدودسازی فایل‌های اجرایی تغییرپسوندیافته مثل PE/ELF) و عدم اعتماد به `Content-Type` کلاینت.
- **مقابله با Path Traversal:** اعتبارسنجی دوگانه در Value Object دامنه و بررسی مسیر نهایی با `Path.GetFullPath`.

### مدیریت فایل و پوشه
- آپلود تک و چندتایی با نمایش درصد پیشرفت واقعی و قابلیت لغو (`AbortController`).
- پوشه‌های تودرتو همراه با **Breadcrumb Navigation** و جلوگیری از ایجاد حلقه (**Circular Hierarchy**).
- نمای Grid و List، جست‌وجو، فیلتر نوع فایل، مرتب‌سازی، صفحه‌بندی، ستاره‌دار کردن، تغییر نام، Move و Copy.
- پیش‌نمایش امن درون مرورگر برای **تصویر، PDF، ویدیو و صدا** (سایر فایل‌ها فقط دانلود می‌شوند).

### سطل زباله، اشتراک‌گذاری و سهمیه فضا
- **Soft-Delete دسته‌ای:** با حذف پوشه، تمام زیرپوشه‌ها و فایل‌های درون آن با یک `DeletedBatchId` مشترک علامت‌گذاری می‌شوند تا بازیابی دقیقاً همان دسته را برگرداند.
- **حذف دائمی و پاک‌سازی خودکار:** آزادسازی اتمی سهمیه `UserStorageQuota` (محافظت‌شده با `rowversion`) و پاک‌سازی دوره‌ای آیتم‌های منقضی‌شده و فایل‌های `.temp` یتیم.
- **لینک اشتراک‌گذاری امن:** تولید توکن تصادفی رمزنگاری‌شده (فقط هش SHA-256 ذخیره می‌شود)، رمز عبور اختیاری، تاریخ انقضا، محدودیت تعداد دسترسی، مجوز `ReadOnly` یا `ReadAndDownload` و لغو فوری.

### امنیت و احراز هویت
- ASP.NET Core Identity با سیاست رمز عبور قوی، Lockout و کنترل نقش (`User`، `Admin`).
- Access Token کوتاه‌عمر (`HMAC-SHA256 JWT`) و **چرخش Refresh Token همراه با تشخیص استفاده مجدد (Reuse Detection)**.
- Rate Limiting روی Endpointهای احراز هویت و لینک‌های عمومی، هدرهای امنیتی سخت‌گیرانه (`nosniff`، `DENY`، `Referrer-Policy`، `CSP`)، CORS محدود و بررسی مالکیت ضد IDOR روی تمام درخواست‌ها.
- لاگ‌گذاری ساخت‌یافته با **Serilog** و پاسخ‌های خطای استاندارد **RFC 9110 `ProblemDetails`** بدون افشای Stack Trace در Production.

---

## تکنولوژی‌های استفاده‌شده

| بخش | تکنولوژی‌ها |
| --- | --- |
| **بک‌اند** | ASP.NET Core Web API (.NET 10)، C#، Entity Framework Core، Microsoft SQL Server، ASP.NET Core Identity، JWT Bearer، FluentValidation، Serilog، Swagger/OpenAPI |
| **فرانت‌اند** | React 19، TypeScript، Vite 6، Tailwind CSS v4، Radix UI / shadcn/ui، Lucide Icons، TanStack Query، React Router، React Hook Form، Zod، Axios |
| **تست** | xUnit، `WebApplicationFactory`، تست‌های یکپارچه‌سازی SQL Server و تست‌های معماری |

---

## راهنمای نصب و اجرا

### پیش‌نیازها
- [.NET SDK 10.0](https://dotnet.microsoft.com/download/dotnet/10.0)
- **Microsoft SQL Server** (نسخه ۲۰۱۹/۲۰۲۲ یا LocalDB)
- **EF Core CLI:** `dotnet tool install --global dotnet-ef`
- **Node.js 20+** و **npm 10+**

### ۱. دریافت پروژه

```bash
git clone https://github.com/<your-username>/CloudVault.git
cd CloudVault
```

### ۲. تنظیم Secretهای محلی بک‌اند

هرگز کلیدهای واقعی یا Connection String شخصی را در فایل‌های `appsettings.json` قرار ندهید. برای محیط توسعه از **User Secrets** استفاده کنید:

```powershell
# تنظیم کلید امضای JWT (حداقل ۳۲ کاراکتر تصادفی)
dotnet user-secrets set "Jwt:SecretKey" "<STRONG_RANDOM_SECRET_KEY>" --project src/CloudVault.Api

# تنظیم Connection String محلی SQL Server
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=CloudVaultDb;Trusted_Connection=True;TrustServerCertificate=True;" --project src/CloudVault.Api

# اختیاری: تعیین مسیر ذخیره‌سازی خارج از پوشه پروژه
dotnet user-secrets set "Storage:RootPath" "D:/CloudVaultStorage" --project src/CloudVault.Api
```

### ۳. اعمال Migrationهای دیتابیس

ساختار دیتابیس منحصراً از طریق **EF Core Migrations** مدیریت می‌شود (از `EnsureCreated()` استفاده نشده است):

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef database update --project src/CloudVault.Infrastructure --startup-project src/CloudVault.Api
```

### ۴. اجرای بک‌اند (API)

```powershell
dotnet run --project src/CloudVault.Api
```

- **Swagger UI:** `http://localhost:5024/swagger`
- **Health Check:** `http://localhost:5024/health`

### ۵. اجرای فرانت‌اند (React + Vite)

```powershell
cd cloudvault-client
npm install
npm run dev
```

مرورگر را روی **`http://localhost:5173`** باز کنید. در محیط توسعه، درخواست‌های `/api` به‌صورت خودکار به `http://localhost:5024` پراکسی می‌شوند.

### ۶. ساخت اولین حساب کاربری

به‌دلیل رعایت اصول امنیتی، هیچ کاربر یا رمز عبور پیش‌فرضی در پروژه تعریف نشده است. از طریق صفحه `http://localhost:5173/register` (یا `POST /api/v1/auth/register`) ثبت‌نام کنید. هر حساب جدید به‌صورت خودکار نقش `User` و **۵ گیگابایت** سهمیه فضا دریافت می‌کند.

قوانین رمز عبور:
- حداقل ۸ کاراکتر
- شامل حرف بزرگ، حرف کوچک، عدد و کاراکتر ویژه

---

## راهنمای تنظیمات (Configuration Reference)

| کلید | توضیح | مقدار نمونه |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | رشته اتصال SQL Server | `Server=localhost;Database=CloudVaultDb;...` |
| `Jwt:Issuer` | صادرکننده توکن JWT | `CloudVault` |
| `Jwt:Audience` | مخاطب توکن JWT | `CloudVault.Client` |
| `Jwt:SecretKey` | کلید امضای HMAC-SHA256 (حداقل ۳۲ کاراکتر) | از User Secrets / متغیر محیطی |
| `Jwt:AccessTokenMinutes` | مدت اعتبار Access Token (دقیقه) | `15` |
| `Jwt:RefreshTokenDays` | مدت اعتبار Refresh Token (روز) | `7` |
| `Storage:Provider` | نوع ذخیره‌ساز (`Local`) | `Local` |
| `Storage:RootPath` | مسیر ریشه ذخیره‌سازی خارج از Web Root | `/srv/cloudvault/storage` |
| `Storage:MaxFileSizeBytes` | حداکثر حجم مجاز هر فایل (بایت) | `104857600` (100 MiB) |
| `Cors:AllowedOrigins` | دامنه‌های مجاز فرانت‌اند | `["https://vault.example.com"]` |
| `RateLimiting:AuthPermitLimit` | سقف درخواست در دقیقه به ازای هر IP | `10` |
| `Maintenance:Enabled` | فعال‌سازی سرویس پاک‌سازی پس‌زمینه | `true` |
| `Maintenance:CleanupIntervalMinutes` | فاصله اجرای پاک‌سازی دوره‌ای (دقیقه) | `60` |
| `Maintenance:TrashRetentionDays` | مدت نگهداری آیتم‌ها در سطل زباله (روز) | `30` |

---

## اجرای تست‌ها و Build

### بک‌اند
```powershell
dotnet build CloudVault.sln
dotnet test CloudVault.sln
```

### فرانت‌اند
```powershell
cd cloudvault-client
npm run typecheck
npm run build
```

> **نکته:** تست‌های یکپارچه‌سازی (`CloudVault.IntegrationTests`) از دیتابیس SQL Server پیکربندی‌شده و یک پوشه ذخیره‌سازی موقت ایزوله استفاده می‌کنند و در پایان داده‌های تستی خود را پاک می‌کنند.

---

## مستندات تکمیلی

- [طراحی دیتابیس و نمودار ER](docs/database-design.md)
- [مرجع کامل REST APIها (`v1`)](docs/api-reference.md)
- [راهنمای استقرار Production](docs/deployment.md)

---

## مجوز (License)

این پروژه تحت مجوز [MIT](LICENSE) منتشر شده است.
