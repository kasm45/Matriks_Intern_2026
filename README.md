# CryptoTracker — Staj Projesi

Canlı kripto para takibi, teknik analiz ve sanal (simüle) alım-satım botu içeren full-stack
bir uygulama. Alım-satım botu **gerçek para veya gerçek borsa hesabıyla işlem yapmaz** —
tüm işlemler bu uygulamanın kendi veritabanındaki sanal bir defterde tutulur. Binance
entegrasyonunun kapsamı için aşağıdaki **"Binance Entegrasyonu — Kapsam"** bölümüne bakın.

**Stack:** ASP.NET Core 9 · React 18 · MSSQL · Docker · JWT · Binance API (public + Testnet) · klinecharts

---

## Kurulum

### Gereksinimler
- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- [Node.js 18+](https://nodejs.org/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop)

### Önemli not
- Komutları depo kökünden başlatın.
- `backend/src/CryptoTracker.API` klasörüne gidin; `backend/backend/src/...` gibi çift `backend` yolu kullanmayın.
- SQL Server konteynerini çalıştırmadan önce Docker Desktop açık olmalı.

### 1. Repoyu klonla
```bash
git clone <repo-url>
cd CryptoTracker
```

### 2. Veritabanını başlat
```bash
cd backend
docker-compose up -d db
```

`db` servisine bir healthcheck eklendi (bkz. `backend/docker-compose.yml`), bu yüzden
"~15 saniye bekle" yerine hazır olmasını bekleyebilirsiniz:
```bash
docker-compose up -d db --wait
```
Compose sürümünüz `--wait` desteklemiyorsa `docker-compose ps` ile `db` servisinin
`healthy` durumuna geçmesini bekleyin.

Not: bu compose dosyası **sadece SQL Server**'ı ayağa kaldırır. Backend `dotnet run` ile,
frontend `npm start` ile native çalıştırılır (bkz. adım 4 ve 5) — bu, depoda halihazırda
doğrulanmış, güvenilir yöntemdir. `backend/Dockerfile` API için bir imaj tanımlar ama
docker-compose'a dahil edilmedi; bkz. **Known Limitations**.

### 3. Backend ayarlarını tamamla

`backend/src/CryptoTracker.API/appsettings.Development.json` dosyasını oluşturun
(bu dosya `.gitignore`'da — repoda yok, elle oluşturmanız gerekiyor):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=127.0.0.1,14330;Database=CryptoTrackerDb;User Id=SA;Password=YourStrong@Passw0rd;TrustServerCertificate=True;"
  },
  "Jwt": {
    "Key": "en-az-32-karakterlik-kendi-secret-keyiniz"
  },
  "BinanceTestnet": {
    "ApiKey": "testnet.binance.vision üzerinden aldığınız key",
    "ApiSecret": "testnet.binance.vision üzerinden aldığınız secret"
  }
}
```

Binance Testnet key/secret olmadan da uygulama tamamen çalışır — bu key/secret **sadece**
`GET /api/Testnet/account` (Admin, tanılama amaçlı) uç noktası için gereklidir; onsuz bu uç
nokta hata döner. Alım-satım botu bu key/secret'a **bağımlı değildir**, botun kendisi hiçbir
Testnet/gerçek emri göndermez (bkz. aşağıdaki "Binance Entegrasyonu — Kapsam"). Key almak
için: `testnet.binance.vision` adresine GitHub hesabınızla giriş yapıp bir HMAC API key
oluşturun. **Bu değerleri asla `appsettings.json`'a yazmayın veya commit etmeyin.**

Development dışındaki ortamlarda (`ASPNETCORE_ENVIRONMENT` != `Development`) ek olarak
`Jwt:Key` gerçek bir değere ayarlanmalıdır — placeholder değerle çalıştırma denemesi
uygulamanın başlangıçta hata vermesine neden olur (bkz. `Program.cs`, kasıtlı bir
"fail-fast" güvenlik önlemi).

### 4. Backend'i çalıştır
```bash
cd backend/src/CryptoTracker.API
dotnet restore
dotnet ef database update
dotnet run
# → http://localhost:5002
# → http://localhost:5002/swagger
# → http://localhost:5002/health
```

Eğer `dotnet run` farklı bir port açarsa, [backend/src/CryptoTracker.API/Properties/launchSettings.json](./backend/src/CryptoTracker.API/Properties/launchSettings.json) dosyasının uygulandığını kontrol edin.

### Yaygın hata nedenleri
- Docker Desktop kapalıysa `docker-compose up -d db` çalışmaz.
- Komutlar yanlış klasörde çalıştırılırsa `No project was found` hatası gelir.
- `dotnet ef database update` için ilk migration'ın repoda bulunması gerekir.
- `JWT Key is not configured` hatası, `appsettings.Development.json` eksikse oluşur.
- Migration çakışması yaşarsanız: aynı tabloyu iki farklı migration ekliyor olabilir —
  `dotnet ef migrations remove` ile geri alıp tek migration'da yeniden oluşturun.

### 5. Frontend'i çalıştır
```bash
cd frontend
npm install
npm start
# → http://localhost:3000
```

### 6. Testleri çalıştır (opsiyonel)
```bash
cd backend
dotnet test
```

Frontend için otomatik test seti bulunmuyor (bkz. **Known Limitations**). Üretim derlemesini
doğrulamak için:
```bash
cd frontend
npm run build
```

### Test kullanıcısı (sadece Development ortamında otomatik oluşturulur)
| Alan | Değer |
|------|-------|
| Username | admin |
| Password | Admin123! |
| Roller | Admin, User |

> Bu bilgiler kaynak kodda (`Data/DataSeeder.cs`) açıkça yazılı — repo public olduğu için
> bilerek burada. **Bu hesap yalnızca `ASPNETCORE_ENVIRONMENT=Development` iken seed edilir.**
> Development dışındaki ortamlarda hiçbir admin hesabı otomatik oluşturulmaz; bunun yerine
> `Seed:Admin:Username` / `Seed:Admin:Email` / `Seed:Admin:Password` konfigürasyonu (örn.
> `Seed__Admin__Username` gibi ortam değişkenleri ile) sağlanmalıdır — üçü birden eksiksiz
> ve şifre en az 12 karakter değilse, o ortamda hiç admin seed edilmez (bkz. `DataSeeder.cs`).
> İlk adminin bu şekilde bile hiç yapılandırılmadığı bir dağıtımda, sıfır adminle başlar;
> ilk admin ya bu konfigürasyonla ya da veritabanına elle bir `UserRole` eklenerek
> sağlanmalıdır — bkz. **Known Limitations**.

---

## Özellikler

**Kimlik & Kullanıcı**
Kayıt/giriş (JWT), şifremi unuttum/sıfırlama, profil görüntüleme/düzenleme, şifre
değiştirme, rol yönetimi (Admin/SuperAdmin/User). Register/Login/forgot-password/
reset-password uçları IP başına dakikada 10 istekle sınırlıdır (rate limiting, bkz. aşağı).

**Kripto Takip**
Binance WebSocket üzerinden 20 coin için canlı fiyat akışı, arama/sıralama, favori
listesi (watchlist), coin detay sayfası, TRY/USD dönüştürücü, açık/koyu tema.

**Grafik & Teknik Analiz**
`klinecharts` ile mum/OHLC grafiği, zaman aralığı seçimi, RSI/EMA/Bollinger Bands
indikatörleri, manuel trend çizgisi çizimi (uzatma, tür değiştirme).

**Fiyat Alarmları**
Dakikalık/saatlik/günlük periyotlarla arka planda (`AlertMonitorService`) çalışan kalıcı
alarm sistemi — kullanıcı uygulamada olmasa bile Binance verisine göre kontrol edilir.

**Sanal Portföy**
Her kullanıcı 10.000 USD sanal bakiye ile başlar, coin detay sayfasından alım/satım
yapabilir, işlem geçmişini ve kâr/zararını görebilir. Kullanıcılar arası liderlik tablosu.

**Alım-Satım Botu**
RSI eşiğine göre çalışan, arka planda (`BotMonitorService`) periyodik kontrol yapan bir
bot. Sinyal oluşunca doğrudan kullanıcının **sanal portföy defterine** (bu uygulamanın
kendi veritabanı) BUY/SELL işler — bkz. "Binance Entegrasyonu — Kapsam" için botun Binance
Testnet ile ilişkisinin tam olarak ne olduğu/olmadığı. Seçilen tarih aralığında botun
geçmişte nasıl sonuç verdiğini gösteren **backtest** raporu (grafik üzerinde alış/satış
okları + RSI paneli + sinyal tablosu) — backtest de gerçek/Testnet emri göndermez, saf
hesaplamadır.

**Admin Paneli**
Tüm kullanıcıların bot ve portföy aktivitesini görüntüleme, şüpheli/aşırı işlem yapan
botları tespit etme ve durdurma (kill switch), denetim günlüğü (audit log — bot
durdurma/işaretleme ve rol atama/kaldırma olaylarını kapsar), geri bildirim listesi,
haftalık yeni kullanıcı istatistiği.

**Diğer**
Kullanıcı geri bildirim formu. `GET /health` (kimlik doğrulama gerektirmez) — API'nin ve
veritabanı bağlantısının ayakta olup olmadığını raporlar; container/orkestrasyon health
probe'ları için.

---

## Binance Entegrasyonu — Kapsam

Bu proje Binance ile **iki ayrı, birbirinden bağımsız** entegrasyon içerir. Karışıklığı
önlemek için net şekilde ayrılıyor:

1. **Binance Public API (piyasa verisi)** — kimlik doğrulama gerektirmez. Canlı fiyat akışı
   (WebSocket, frontend'den doğrudan), geçmiş mum/kline verisi (REST, backend'den —
   `BinanceKlineService`) buradan gelir. RSI, botun ve backtest'in kullandığı tüm
   göstergeler bu genel veriyle backend'de hesaplanır.

2. **Binance Testnet API (kimlik doğrulamalı hesap sorgusu — SADECE bu)** —
   `BinanceTestnetClient`, HMAC-SHA256 ile imzalanmış istekler atabilen gerçek bir
   istemcidir, ama tek bir metodu vardır: `GetAccountAsync()` (Testnet hesap bakiyesini
   okur). Bu, yalnızca `GET /api/Testnet/account` (Admin, tanılama amaçlı) uç noktasından
   çağrılır. **Bu istemcide emir gönderen (`POST /api/v3/order`) hiçbir metot yoktur ve bu
   istemci botun/portföyün işlem akışında hiçbir yerde çağrılmaz.**

3. **Alım-satım botu ve manuel alım/satım → dahili sanal defter** — `BotAutoTradeExecutor`
   ve `PortfolioController`'daki al/sat uçları yalnızca `PortfolioService`'i çağırır;
   `PortfolioService` yalnızca bu uygulamanın kendi SQL Server veritabanındaki
   `User.VirtualBalance` / `PortfolioHolding` / `Transaction` kayıtlarını günceller. Kodun
   kendi XML doc yorumları da bunu açıkça belirtir (`BacktestService`: *"Does not execute
   trades... or call any order endpoints"*; `BotController.Backtest`/`DebugExecute`:
   *"Never places orders"* / *"Does not place real/Testnet orders"*).

Kısacası: **Testnet entegrasyonu gerçek, ama kapsamı kimlik doğrulamalı bakiye sorgusuyla
sınırlı; botun kendisi hiçbir gerçek veya Testnet emri göndermez.** Daha önceki bir sürümde
bu README ve bazı görev tanımları botun "Binance Testnet'e gerçek emir gönderdiğini"
ima ediyordu — bu, kodun mevcut davranışını doğru yansıtmıyordu ve düzeltildi. Haftalık
`TASKS_HAFTA*.md` dosyaları o haftanın **planlanan** kapsamını gösteren tarihsel kayıtlardır
ve olduğu gibi bırakıldı; bu bölüm sadece **mevcut** davranışı netleştirir.

---

## Güvenlik Notları (bu staj döneminde eklenen sertleştirmeler)

- **CORS:** Artık konfigürasyon üzerinden yönetiliyor (`Cors:AllowedOrigins`, bir string
  dizisi). Development ortamında `http://localhost:3000` her zaman otomatik izinlidir.
  Development dışında hiç origin konfigüre edilmemişse politika **hiçbir origin'e izin
  vermez** (AllowAnyOrigin'e asla düşülmez) — cross-origin tarayıcı istekleri, origin(ler)
  konfigüre edilene kadar reddedilir.
- **Güvenlik başlıkları:** `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`,
  `Referrer-Policy: no-referrer` tüm ortamlarda eklenir. Development dışında ayrıca
  `UseHsts()` + `UseHttpsRedirection()` etkinleştirilir. Content-Security-Policy
  **bilerek eklenmedi** — doğru bir CSP, frontend'in nihai deploy origin'ine/CDN'ine bağlıdır
  ve kör bir CSP React uygulamasını kırabilir; bu, deploy'a özgü bir karardır.
- **Rate limiting:** `/api/Auth/register`, `/login`, `/forgot-password`, `/reset-password`
  uçları IP başına dakikada 10 istekle sınırlı (.NET 9 yerleşik `Microsoft.AspNetCore.RateLimiting`).
  Diğer tüm (kimlik doğrulamalı) trafik etkilenmez.
- **Varsayılan admin hesabı:** Artık yalnızca Development ortamında otomatik seed edilir
  (yukarıdaki "Test kullanıcısı" bölümüne bakın).
- **JWT secret:** Placeholder değerle Development dışında başlatma denemesi artık
  uygulamanın başlangıçta çökmesine (fail-fast) neden olur.
- **Login/Register/Password-reset girdi doğrulama:** Boş/çok kısa şifre, biçimsiz email,
  boş kullanıcı adı artık backend'de 400 ile reddediliyor (önceden bazıları işlenmemiş
  500 hatasına düşüyordu). Login artık hesap var/yok bilgisini sızdırmayan tek bir genel
  hata mesajı döner.
- **Denetim günlüğü (audit log):** Bot durdurma/işaretleme olaylarına ek olarak artık rol
  atama/kaldırma (`RoleController`) da kaydediliyor. Kapsam yine de **dar** — genel bir
  uygulama denetim izi değildir (login, portföy işlemi gibi olaylar loglanmaz).

---

## API Uçları (özet)

Tüm uçların ayrıntılı şeması için backend çalışırken `/swagger` adresine bakın (JWT Bearer
kimlik doğrulaması Swagger UI'da "Authorize" butonuyla desteklenir). Kısa özet:

| Controller | Ne işe yarar |
|---|---|
| `AuthController` | Kayıt, giriş, şifre sıfırlama, profil (`/me`) — hassas uçlar rate-limited |
| `RoleController` | Rol listeleme/oluşturma/atama (Admin) — atama/kaldırma audit loglanır |
| `WatchlistController` | Favori coin ekleme/çıkarma |
| `AlertController` | Fiyat alarmı oluşturma/listeleme/silme |
| `PortfolioController` | Bakiye, holdings, işlem geçmişi, alım/satım, liderlik tablosu |
| `BotController` | Bot oluşturma/yönetme, sinyaller, performans, backtest |
| `FeedbackController` | Geri bildirim gönderme/listeleme (Admin) |
| `TestnetController` | Binance Testnet **hesap bakiyesi sorgusu** (Admin, tanılama amaçlı — emir göndermez) |
| `AdminController` | Tüm bot/portföy gözetimi, kill switch, audit log |
| `DashboardController` | Haftalık yeni kullanıcı istatistiği (Admin) |

`GET /health` — kimlik doğrulama gerektirmez, API + veritabanı bağlantı durumunu döner.

---

## Proje Yapısı

```
CryptoTracker/
├── backend/
│   ├── docker-compose.yml   ← sadece SQL Server (healthcheck'li)
│   ├── Dockerfile           ← API imajı (compose'a dahil değil, bkz. Known Limitations)
│   ├── src/CryptoTracker.API/
│   │   ├── Controllers/     ← API endpoint'leri (yukarıdaki tablo)
│   │   ├── Models/          ← Veritabanı modelleri
│   │   ├── DTOs/             ← Request / Response nesneleri
│   │   ├── Services/        ← İş mantığı (bot, alarm, backtest, testnet, cors, vb.)
│   │   ├── Data/             ← DbContext + DataSeeder
│   │   ├── Migrations/      ← EF Core migration geçmişi
│   │   └── Middleware/      ← Hata yakalama
│   └── tests/CryptoTracker.API.Tests/  ← Servis ve entegrasyon testleri
└── frontend/
    └── src/
        ├── components/       ← Navbar, CryptoCard/Grid, ChartModule, IndicatorPanel,
        │                        BacktestReport, TradeForm, BotSignalApproval, vb.
        ├── pages/            ← Home, SignIn/Up, Profile, Dashboard, Watchlist,
        │                        CoinDetail, Portfolio, Bot, AdminBots, Leaderboard,
        │                        Converter, Feedback, ForgotPassword/ResetPassword
        ├── services/         ← API çağrıları (apiService.js), binanceService.js
        ├── hooks/            ← useBinancePrices
        └── context/          ← Auth, Price, Theme, Currency, Watchlist
```

---

## Görev Geçmişi

Her haftanın görev tanımları ayrı dosyalarda tutuluyor (tarihsel kayıtlar — o haftanın
**planlanan** kapsamını gösterir, geriye dönük güncellenmez; bu README'nin yukarıdaki
bölümleri **mevcut** davranışı yansıtır):

| Dosya | İçerik |
|---|---|
| [TASKS_HAFTA3.md](./TASKS_HAFTA3.md) | Auth, kullanıcı/rol yönetimi, watchlist, alarm, converter, admin, feedback |
| [TASKS_HAFTA4.md](./TASKS_HAFTA4.md) | Grafik modülü (klinecharts), EMA/RSI/Bollinger, trend çizimi, kalıcı alarm |
| [TASKS_HAFTA5.md](./TASKS_HAFTA5.md) | Sanal portföy / mock alım-satım, liderlik tablosu |
| [TASKS_HAFTA6.md](./TASKS_HAFTA6.md) | RSI tabanlı alım-satım botu (onaylı sinyal modeli) |
| [TASKS_HAFTA7.md](./TASKS_HAFTA7.md) | Binance Testnet entegrasyonu, onay akışının kaldırılması, backtest, trend çizgisi menüsü |
| [TASKS_HAFTA8.md](./TASKS_HAFTA8.md) | Taslak — admin gözetim paneli, EMA stratejisi, e-posta bildirimi |

---

## Known Limitations

Honest, current limitations that remain after the security/quality hardening pass in this
repository — useful context for anyone (including an internship report) describing what
this project does and does not do.

- **JWT is stored in browser `localStorage`** (see `frontend/src/services/apiService.js`),
  not an httpOnly cookie. This is readable by any script on the page, so a successful XSS
  attack could exfiltrate the token. Moving to httpOnly cookies would require a backend
  cookie-auth flow, CSRF protection, and a same-site deployment story — a larger
  architecture change than this pass makes. Mitigations already in place: the token is
  attached in one centralized interceptor (not duplicated per call site), it expires after
  8 hours, and logout removes it immediately.
- **No frontend automated test suite.** `frontend/package.json` has no `test` script and no
  `*.test.js` files exist. `npm run build` is verified to succeed; that checks compilation,
  not runtime behavior.
- **No CI/CD.** `.github/` contains only an issue template and a PR template — no GitHub
  Actions workflow runs the backend test suite, frontend build, or any linting automatically.
- **Binance Testnet integration does not submit orders.** See "Binance Entegrasyonu —
  Kapsam" above — Testnet is used only for an authenticated account/balance query; the
  trading bot and manual buy/sell operate exclusively on this application's internal
  virtual ledger.
- **The API container is not composed.** `backend/Dockerfile` builds a working API image,
  but `docker-compose.yml` provisions only SQL Server. Composing the API too would need
  container networking (`Server=db,1433` instead of `127.0.0.1,14330`), JWT/connection-string
  environment variables, and an explicit `ASPNETCORE_ENVIRONMENT`; this was evaluated but
  not added in this pass because it could not be end-to-end verified against a running
  container in the environment this pass was done in. The native `dotnet run` / `npm start`
  workflow (documented above) is the verified path.
- **No admin account exists by default outside Development.** If a non-Development
  deployment does not configure `Seed:Admin:*`, it starts with zero administrators.
  Provisioning the first admin then requires either configuring `Seed:Admin:*` before first
  run, or inserting the initial `UserRole` row directly.
- **No Content-Security-Policy.** Deliberately omitted rather than guessed — a correct CSP
  depends on the frontend's final deployment origin/CDN, which is environment-specific.
- **Deployment configuration (real Cors:AllowedOrigins, Jwt:Key, DB connection string,
  Seed:Admin values, TLS/reverse-proxy setup) is environment-specific and intentionally not
  included here** — see the "Güvenlik Notları" section above for what is now
  configuration-driven versus what still requires per-deployment values.
- **Audit logging is narrow in scope.** It covers bot force-stop/flag and role
  assignment/removal only — it is not a general application audit trail (e.g. logins and
  portfolio transactions are not logged there).
