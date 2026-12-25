# مرجع APIهای CloudVault (`v1`)

تمام Endpointها (به‌جز `register`، `login`، `refresh`، `/health` و `/api/v1/public/shares/*`) نیازمند هدر `Authorization: Bearer <accessToken>` هستند.

پاسخ‌های خطا از استاندارد **RFC 9110 `ProblemDetails`** / **`ValidationProblemDetails`** پیروی می‌کنند و شامل فیلدهای `code` و `traceId` هستند.

---

## سلامت سرویس (System)

| متد | مسیر | دسترسی | توضیح |
|---|---|---|---|
| `GET` | `/health` | عمومی | بررسی سلامت API و اتصال واقعی به SQL Server |

---

## احراز هویت و کاربر (`/api/v1/auth`)

| متد | مسیر | دسترسی | Rate Limit | توضیح |
|---|---|---|---|---|
| `POST` | `/api/v1/auth/register` | عمومی | بله (`auth`) | ثبت‌نام کاربر جدید، تخصیص نقش `User` و ایجاد سهمیه پیش‌فرض `5 GiB` |
| `POST` | `/api/v1/auth/login` | عمومی | بله (`auth`) | ورود و دریافت `AccessToken` + `RefreshToken` (با Lockout) |
| `POST` | `/api/v1/auth/refresh` | عمومی | بله (`auth`) | چرخش `RefreshToken` همراه با **Reuse Detection** |
| `POST` | `/api/v1/auth/logout` | احراز هویت | خیر | لغو `RefreshToken` فعلی (یا تمام نشست‌های فعال) |
| `GET` | `/api/v1/auth/me` | احراز هویت | خیر | دریافت پروفایل کاربر جاری |
| `PUT` | `/api/v1/auth/me` | احراز هویت | خیر | ویرایش نام نمایشی کاربر |
| `POST` | `/api/v1/auth/change-password` | احراز هویت | بله (`auth`) | تغییر رمز عبور و لغو تمام `RefreshToken`های فعال |

---

## مدیریت فایل‌ها (`/api/v1/files`)

| متد | مسیر | توضیح |
|---|---|---|
| `POST` | `/api/v1/files/upload?folderId=` | آپلود استریمی تک‌فایل (`multipart/form-data`, فیلد `file`) با بررسی Magic Bytes و Quota |
| `POST` | `/api/v1/files/upload/batch?folderId=` | آپلود چندتایی (`files`) با گزارش تفکیکی موفق/خطادار |
| `GET` | `/api/v1/files` | لیست صفحه‌بندی‌شده (`folderId`, `search`, `category`, `starredOnly`, `recentOnly`, `sortBy`, `sortDescending`, `page`, `pageSize`) |
| `GET` | `/api/v1/files/{id}` | دریافت جزئیات و `Checksum` (SHA-256) فایل |
| `GET` | `/api/v1/files/{id}/download?inline=false` | دانلود استریمی با Range Processing، `X-Content-Type-Options: nosniff` و `Cache-Control: private, no-store` |
| `PUT` | `/api/v1/files/{id}/rename` | تغییر نام همراه با بررسی مجدد پسوند مجاز |
| `POST` | `/api/v1/files/{id}/move` | جابه‌جایی فایل به پوشه دیگر یا ریشه (`targetFolderId: null`) |
| `POST` | `/api/v1/files/{id}/copy` | کپی مستقل فایل با بررسی سهمیه و `StorageKey` جدید |
| `PUT` | `/api/v1/files/{id}/star` | ستاره‌دار یا حذف ستاره فایل |
| `DELETE` | `/api/v1/files/{id}` | انتقال فایل به سطل زباله (Soft-Delete) |

---

## مدیریت پوشه‌ها (`/api/v1/folders`)

| متد | مسیر | توضیح |
|---|---|---|
| `POST` | `/api/v1/folders` | ایجاد پوشه جدید (جلوگیری از نام تکراری هم‌سطح با `409`) |
| `GET` | `/api/v1/folders` | لیست پوشه‌ها همراه با تعداد زیرپوشه و فایل (`parentFolderId`, `starredOnly`, `search`) |
| `GET` | `/api/v1/folders/{id}` | جزئیات پوشه، **Breadcrumb Navigation**، زیرپوشه‌ها و فایل‌ها |
| `PUT` | `/api/v1/folders/{id}` | تغییر نام پوشه |
| `POST` | `/api/v1/folders/{id}/move` | جابه‌جایی پوشه (جلوگیری از **Circular Hierarchy** با `400 circular_folder_hierarchy`) |
| `PUT` | `/api/v1/folders/{id}/star` | ستاره‌دار یا حذف ستاره پوشه |
| `DELETE` | `/api/v1/folders/{id}` | Soft-Delete آبشاری پوشه و تمام فرزندان با `DeletedBatchId` مشترک |

---

## سطل زباله (`/api/v1/trash`)

| متد | مسیر | توضیح |
|---|---|---|
| `GET` | `/api/v1/trash` | لیست فایل‌ها و پوشه‌های حذف‌شده همراه با تاریخ حذف و انقضا |
| `POST` | `/api/v1/trash/{id}/restore` | بازیابی فایل یا بازیابی دسته‌ای پوشه (`DeletedBatchId`) |
| `DELETE` | `/api/v1/trash/{id}` | حذف دائمی آیتم، آزادسازی سهمیه و حذف فایل فیزیکی روی دیسک |
| `DELETE` | `/api/v1/trash` | خالی کردن کامل سطل زباله (Empty Trash) |

---

## اشتراک‌گذاری فایل (`/api/v1/shares` و `/api/v1/public/shares`)

| متد | مسیر | دسترسی | توضیح |
|---|---|---|---|
| `POST` | `/api/v1/shares` | احراز هویت | ایجاد لینک اشتراک‌گذاری (توکن خام فقط یک‌بار بازگردانده می‌شود) |
| `GET` | `/api/v1/shares` | احراز هویت | لیست لینک‌های ایجادشده توسط کاربر جاری |
| `DELETE` | `/api/v1/shares/{id}` | احراز هویت | لغو فوری (Revoke) لینک اشتراک‌گذاری |
| `GET` | `/api/v1/public/shares/{token}` | عمومی (`auth` limit) | دریافت اطلاعات عمومی فایل (بدون افشای شناسه داخلی دیتابیس) |
| `POST` | `/api/v1/public/shares/{token}/access?download=false` | عمومی (`auth` limit) | دسترسی به فایل با رمز عبور اختیاری؛ حالت `ReadOnly` دانلود را با `403` مسدود می‌کند |

---

## داشبورد و سهمیه فضا (`/api/v1/dashboard`)

| متد | مسیر | توضیح |
|---|---|---|
| `GET` | `/api/v1/dashboard/summary` | خلاصه مصرف فضا، تعداد فایل/پوشه/ستاره‌دار/لینک فعال/Trash، ۱۰ فایل اخیر و نمودار دسته‌بندی |
| `GET` | `/api/v1/dashboard/storage-usage` | جزئیات دقیق سهمیه مصرفی، حجم Trash و تفکیک بر اساس `FileCategory` |
