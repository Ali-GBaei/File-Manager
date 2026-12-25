# راهنمای استقرار Production پلتفرم CloudVault

این سند نکات ضروری برای استقرار امن و پایدار **CloudVault** روی سرور **Linux** (یا Windows Server) را پوشش می‌دهد.

---

## ۱. متغیرهای محیطی الزامی بک‌اند

هیچ کلید یا Connection String محیط Production نباید درون فایل‌های Git ذخیره شود. از **متغیرهای محیطی** (یا Secret Manager مانند Vault / Azure Key Vault) استفاده کنید:

```bash
export ASPNETCORE_ENVIRONMENT=Production
export ConnectionStrings__DefaultConnection="Server=<DB_HOST>;Database=CloudVaultDb;User Id=<USER>;Password=<STRONG_PASSWORD>;Encrypt=True;TrustServerCertificate=False;"
export Jwt__Issuer="CloudVault"
export Jwt__Audience="CloudVault.Client"
export Jwt__SecretKey="<CRYPTO_RANDOM_MIN_32_CHARS>"
export Storage__Provider="Local"
export Storage__RootPath="/srv/cloudvault/storage"
export Cors__AllowedOrigins__0="https://vault.example.com"
export AllowedHosts="api.vault.example.com"
```

---

## ۲. آماده‌سازی مسیر ذخیره‌سازی (Storage)

- مسیر ذخیره‌سازی باید **خارج از Web Root** و **خارج از پوشه اجرای برنامه** باشد:
  ```bash
  sudo mkdir -p /srv/cloudvault/storage/.temp
  sudo chown -R cloudvault:cloudvault /srv/cloudvault/storage
  sudo chmod 750 /srv/cloudvault/storage
  ```
- اطمینان حاصل کنید کاربر سرویس برنامه فقط به همین مسیر دسترسی نوشتن و خواندن دارد.
- برای انتقال به **Amazon S3** یا **MinIO** در آینده، پیاده‌سازی جدیدی از `IFileStorage` در `CloudVault.Infrastructure/Storage/` اضافه کرده و در `DependencyInjection.cs` به `StorageProviderType.S3` متصل کنید (بدون تغییر Use Caseهای لایه `Application`).

---

## ۳. اعمال Migrationهای دیتابیس

در استقرارهای Production، به‌جای اجرای خودکار هنگام بالا آمدن سرویس، اسکریپت SQL یا Migration Bundle تولید کنید:

```powershell
# تولید EF Core Migration Bundle برای Linux
dotnet ef migrations bundle --project src/CloudVault.Infrastructure --startup-project src/CloudVault.Api --self-contained -r linux-x64 -o efbundle
```

سپس روی سرور یا در Pipeline استقرار:
```bash
./efbundle --connection "$ConnectionStrings__DefaultConnection"
```

---

## ۴. انتشار (Publish) بک‌اند و فرانت‌اند

### بک‌اند (.NET 10)
```powershell
dotnet publish src/CloudVault.Api/CloudVault.Api.csproj -c Release -o ./publish/api
```

### فرانت‌اند (React + Vite)
```powershell
cd cloudvault-client
$env:VITE_API_BASE_URL = "https://api.vault.example.com/api/v1"
npm ci
npm run build
```
خروجی ایستا در پوشه `cloudvault-client/dist/` آماده میزبانی با Nginx یا CDN است.

---

## ۵. پیکربندی نمونه Nginx (Reverse Proxy + SPA)

```nginx
# Frontend SPA (vault.example.com)
server {
    listen 443 ssl http2;
    server_name vault.example.com;

    root /var/www/cloudvault-client;
    index index.html;

    location / {
        try_files $uri $uri/ /index.html;
    }
}

# Backend API (api.vault.example.com)
server {
    listen 443 ssl http2;
    server_name api.vault.example.com;

    client_max_body_size 110m;

    location / {
        proxy_pass http://127.0.0.1:5000;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_request_buffering off; # مهم برای آپلود استریمی
    }
}
```

> **نکته مهم:** گزینه `proxy_request_buffering off;` باعث می‌شود آپلودهای حجیم مستقیماً به ASP.NET Core استریم شوند.

---

## ۶. استراتژی پشتیبان‌گیری (Backup)

1. **SQL Server (`CloudVaultDb`):** پشتیبان‌گیری کامل روزانه + Transaction Log Backup ساعتی.
2. **Storage (`/srv/cloudvault/storage`):** Snapshot یا Sync افزایشی روزانه (به‌جز پوشه `.temp`).
3. **هماهنگی:** همیشه از هم‌زمانی یا بازه نزدیک پشتیبان‌گیری دیتابیس و Storage مطمئن شوید تا متادیتا و فایل‌های فیزیکی سازگار بمانند.

---

## ۷. چک‌لیست امنیتی پیش از Go-Live

- [ ] `ASPNETCORE_ENVIRONMENT=Production` تنظیم شده است (Swagger به‌صورت خودکار غیرفعال می‌شود و Stack Trace افشا نمی‌شود).
- [ ] `Jwt__SecretKey` تصادفی، قوی و حداقل ۳۲ کاراکتر از طریق متغیر محیطی تنظیم شده است.
- [ ] `HTTPS` اجباری با گواهی معتبر روی Frontend و API فعال است.
- [ ] `Cors__AllowedOrigins` فقط دامنه دقیق فرانت‌اند را شامل می‌شود (هرگز `*`).
- [ ] `TrustServerCertificate=False` روی اتصال SQL Server در محیط Production تنظیم شده است.
- [ ] `AllowedHosts` به دامنه واقعی API محدود شده است.
- [ ] دسترسی به مسیر `/srv/cloudvault/storage` از طریق وب‌سرور کاملاً مسدود است.
- [ ] پشتیبان‌گیری خودکار دیتابیس و Storage و فرآیند بازیابی تست شده است.
- [ ] `RateLimiting__AuthPermitLimit` متناسب با ترافیک واقعی تنظیم شده است.
