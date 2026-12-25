# طراحی دیتابیس CloudVault (SQL Server)

این سند طراحی نرمال‌شده دیتابیس **CloudVaultDb** روی **Microsoft SQL Server** را برای پیاده‌سازی در فاز ۳ (EF Core Migrations) مشخص می‌کند.

> **نکته معماری:** کلاس `ApplicationUser` (مشتق از `IdentityUser<Guid>`) در لایه `Infrastructure` تعریف می‌شود تا لایه `Domain` هیچ وابستگی به ASP.NET Core Identity یا EF Core نداشته باشد. ارتباط تمام موجودیت‌های دامنه با کاربر از طریق شناسه `Guid` (`OwnerId` / `UserId`) برقرار می‌شود.

---

## نمودار ارتباط موجودیت‌ها (ER Diagram)

```mermaid
erDiagram
    ApplicationUser ||--o{ Folder : owns
    ApplicationUser ||--o{ FileItem : owns
    ApplicationUser ||--o{ FileShare : creates
    ApplicationUser ||--o{ RefreshToken : has
    ApplicationUser ||--|| UserStorageQuota : has
    ApplicationUser ||--o{ FileActivity : logs
    Folder ||--o{ Folder : contains
    Folder ||--o{ FileItem : contains
    FileItem ||--o{ FileShare : shared_via

    ApplicationUser {
        uniqueidentifier Id PK
        nvarchar UserName
        nvarchar Email
        nvarchar DisplayName
        datetime2 CreatedAtUtc
    }

    Folder {
        uniqueidentifier Id PK
        nvarchar Name
        nvarchar NormalizedName
        uniqueidentifier ParentFolderId FK "nullable"
        uniqueidentifier OwnerId FK
        bit IsStarred
        bit IsDeleted
        datetime2 DeletedAtUtc "nullable"
        uniqueidentifier DeletedById "nullable"
        uniqueidentifier DeletedBatchId "nullable"
        datetime2 CreatedAtUtc
        datetime2 UpdatedAtUtc
    }

    FileItem {
        uniqueidentifier Id PK
        nvarchar OriginalName
        nvarchar NormalizedName
        nvarchar StoredName
        nvarchar Extension
        nvarchar ContentType
        int Category
        bigint SizeBytes
        int StorageProvider
        nvarchar StorageKey UK
        nvarchar Checksum
        uniqueidentifier FolderId FK "nullable"
        uniqueidentifier OwnerId FK
        bit IsStarred
        bit IsDeleted
        datetime2 DeletedAtUtc "nullable"
        uniqueidentifier DeletedById "nullable"
        uniqueidentifier DeletedBatchId "nullable"
        datetime2 CreatedAtUtc
        datetime2 UpdatedAtUtc
    }

    FileShare {
        uniqueidentifier Id PK
        uniqueidentifier FileItemId FK
        uniqueidentifier OwnerId FK
        nvarchar TokenHash UK
        nvarchar TokenPrefix
        int Permission
        nvarchar PasswordHash "nullable"
        datetime2 ExpiresAtUtc "nullable"
        int MaxAccessCount "nullable"
        int AccessCount
        bit IsRevoked
        datetime2 RevokedAtUtc "nullable"
        datetime2 CreatedAtUtc
        datetime2 UpdatedAtUtc
    }

    RefreshToken {
        uniqueidentifier Id PK
        uniqueidentifier UserId FK
        nvarchar TokenHash UK
        nvarchar JwtId "nullable"
        datetime2 CreatedAtUtc
        datetime2 ExpiresAtUtc
        datetime2 RevokedAtUtc "nullable"
        nvarchar ReplacedByTokenHash "nullable"
        nvarchar CreatedByIp "nullable"
        nvarchar RevokedByIp "nullable"
        nvarchar RevocationReason "nullable"
        nvarchar UserAgent "nullable"
    }

    UserStorageQuota {
        uniqueidentifier Id PK
        uniqueidentifier UserId FK UK
        bigint QuotaBytes
        bigint UsedBytes
        rowversion RowVersion
        datetime2 CreatedAtUtc
        datetime2 UpdatedAtUtc
    }

    FileActivity {
        uniqueidentifier Id PK
        uniqueidentifier UserId FK
        int ActivityType
        int TargetType
        uniqueidentifier TargetId
        nvarchar TargetName
        nvarchar Details "nullable"
        nvarchar IpAddress "nullable"
        datetime2 OccurredAtUtc
    }
```

---

## جداول، کلیدها و رفتار Delete

تمام تاریخ‌ها به صورت **`datetime2` در منطقه زمانی UTC** ذخیره می‌شوند. هیچ محتوای باینری فایلی در SQL Server ذخیره نمی‌شود.

| جدول | کلید اصلی | کلیدهای خارجی و Delete Behavior |
|---|---|---|
| `Folders` | `Id` (`uniqueidentifier`) | `OwnerId -> AspNetUsers.Id` (`Restrict`)، `ParentFolderId -> Folders.Id` (`Restrict`) |
| `Files` | `Id` (`uniqueidentifier`) | `OwnerId -> AspNetUsers.Id` (`Restrict`)، `FolderId -> Folders.Id` (`Restrict`) |
| `FileShares` | `Id` (`uniqueidentifier`) | `FileItemId -> Files.Id` (`Cascade`)، `OwnerId -> AspNetUsers.Id` (`Restrict`) |
| `RefreshTokens` | `Id` (`uniqueidentifier`) | `UserId -> AspNetUsers.Id` (`Cascade`) |
| `UserStorageQuotas` | `Id` (`uniqueidentifier`) | `UserId -> AspNetUsers.Id` (`Cascade`, یکتا) |
| `FileActivities` | `Id` (`uniqueidentifier`) | `UserId -> AspNetUsers.Id` (`Cascade`) |

**دلیل استفاده از `Restrict` روی روابط کاربر/پوشه/فایل:**
1. جلوگیری از خطای `multiple cascade paths` در SQL Server.
2. هنگام حذف فیزیکی فایل یا کاربر، باید ابتدا فایل‌های واقعی روی دیسک پاک شوند و سپس رکورد دیتابیس حذف گردد تا فایل یتیم (Orphan) روی دیسک باقی نماند.
3. هنگام Soft-Delete پوشه، تمام زیرپوشه‌ها و فایل‌های فرزند با یک `DeletedBatchId` مشترک علامت‌گذاری می‌شوند تا هنگام بازیابی (Restore) دقیقاً همان دسته برگردانده شود و فایل‌هایی که قبلاً جداگانه حذف شده‌اند، ناخواسته بازیابی نشوند.

---

## ایندکس‌ها و محدودیت‌های یکتایی (Unique Constraints)

### `Folders`
- **Unique Filtered Index:** `(OwnerId, ParentFolderId, NormalizedName) WHERE [IsDeleted] = 0`
  *(از نام تکراری پوشه در یک مسیر برای یک کاربر جلوگیری می‌کند؛ در SQL Server مقادیر `NULL` در ایندکس یکتا برابر تلقی می‌شوند و ریشه را نیز پوشش می‌دهد.)*
- **Index:** `(OwnerId, IsDeleted, IsStarred)` — برای نمایش سریع Explorer و Starred.
- **Index:** `(IsDeleted, DeletedAtUtc)` — برای پاک‌سازی زمان‌بندی‌شده سطل زباله.
- **Index:** `(DeletedBatchId)` — برای بازیابی سریع دسته‌ای.

### `Files`
- **Unique Index:** `(StorageKey)` — یکتایی کلید نسبی ذخیره‌سازی (`NVARCHAR(512)` = 1024 بایت، کمتر از سقف 1700 بایت SQL Server).
- **Index:** `(OwnerId, FolderId, IsDeleted, NormalizedName)` — کوئری‌های لیست فایل در پوشه، مرتب‌سازی و جست‌وجو.
- **Index:** `(OwnerId, IsDeleted, Category)` — فیلتر بر اساس نوع فایل و آمار داشبورد.
- **Index:** `(OwnerId, IsDeleted, CreatedAtUtc DESC)` — فایل‌های اخیر (Recent Uploads).
- **Index:** `(OwnerId, IsDeleted, IsStarred)` — فایل‌های ستاره‌دار.
- **Index:** `(IsDeleted, DeletedAtUtc)` — پاک‌سازی خودکار سطل زباله.
- **Index:** `(DeletedBatchId)` — بازیابی دسته‌ای همراه پوشه.

### `FileShares`
- **Unique Index:** `(TokenHash)` — هیچ توکن خامی ذخیره نمی‌شود؛ فقط SHA-256 آن ایندکس می‌شود.
- **Index:** `(FileItemId, IsRevoked)` — مدیریت لینک‌های هر فایل.
- **Index:** `(OwnerId, CreatedAtUtc DESC)` — لیست لینک‌های اشتراکی کاربر.

### `RefreshTokens`
- **Unique Index:** `(TokenHash)` — جست‌وجوی سریع و امن توکن.
- **Index:** `(UserId, RevokedAtUtc, ExpiresAtUtc)` — بررسی نشست‌های فعال و لغو گروهی توکن‌ها.

### `UserStorageQuotas`
- **Unique Index:** `(UserId)` — رابطه دقیق یک‌به‌یک با کاربر.
- **Concurrency Token:** ستون سایه (Shadow Property) با نوع `rowversion` برای جلوگیری از Race Condition در آپلودهای هم‌زمان و نقض Quota.
- **Check Constraints:** `QuotaBytes > 0` و `UsedBytes >= 0`.

### `FileActivities`
- **Index:** `(UserId, OccurredAtUtc DESC)` — نمایش سریع تاریخچه فعالیت‌های کاربر.
- **Index:** `(TargetType, TargetId, OccurredAtUtc DESC)` — تاریخچه عملیات یک فایل/پوشه خاص.

---

## سیاست‌های امنیتی و صحت داده در سطح دیتابیس

- **عدم استفاده از شناسه داخلی به‌عنوان توکن عمومی:** `FileShare` و `RefreshToken` با توکن تصادفی رمزنگاری‌شده صادر می‌شوند و فقط `TokenHash` (SHA-256) در دیتابیس ذخیره می‌شود.
- **عدم ذخیره مسیر فیزیکی:** فقط `StorageProvider` و `StorageKey` نسبی ذخیره می‌شوند.
- **Global Query Filter:** در فاز ۳ روی `Folder` و `FileItem` فیلتر `!IsDeleted` اعمال می‌شود و برای سطل زباله و بازیابی از `IgnoreQueryFilters()` استفاده خواهد شد.
- **Check Constraints:**
  - `Files.SizeBytes >= 0`
  - `FileShares.AccessCount >= 0`
  - `FileShares.MaxAccessCount IS NULL OR MaxAccessCount > 0`
  - `UserStorageQuotas.QuotaBytes > 0 AND UsedBytes >= 0`
- **Migrations:** ساختار دیتابیس منحصراً از طریق **EF Core Migrations** مدیریت می‌شود و هیچ‌گاه از `EnsureCreated()` استفاده نمی‌شود.
