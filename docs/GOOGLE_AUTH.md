# Google-вход и JWT в NewYearWishList

Документация для первого знакомства с Google-авторизацией в этом проекте.

Отдельная инструкция по JWT: [JWT.md](./JWT.md).

## Коротко о схеме

В проекте используется не серверный OAuth-редирект, а **Google Identity Services (GIS)** на фронтенде:

```text
Браузер
  │  Google Identity Services (кнопка «Войти через Google»)
  ▼
Google
  │  ID token (credential, JWT, подписан Google)
  ▼
Frontend (Vue)
  │  POST /api/GoogleAuth/google  { credential }
  ▼
Backend (ASP.NET Core)
  ├─ проверяет Google ID token через Google.Apis.Auth
  ├─ находит или создаёт пользователя
  └─ выпускает собственный JWT
        │
        ▼
Frontend хранит JWT и отправляет его в Authorization: Bearer ...
```

Важно различать два токена:

| Токен | Кто выпускает | Зачем нужен |
|---|---|---|
| Google ID token (`credential`) | Google | Подтверждает, кто пользователь. Используется один раз при входе. |
| JWT приложения | Наш backend | Сессия пользователя в API. Живёт несколько дней. |

Google ID token **нельзя** использовать как токен вашего API: у него другая аудитория, короткий срок жизни, и его нельзя отозвать. Он только для проверки личности.

---

## 1. Термины

- **OAuth 2.0** — протокол делегированного доступа.
- **OpenID Connect (OIDC)** — слой поверх OAuth, который добавляет ID token с данными пользователя.
- **Google Identity Services (GIS)** — современный способ встроить кнопку Google-входа в веб-страницу.
- **Client ID** — публичный идентификатор OAuth-приложения. Его можно показывать в браузере.
- **Client Secret** — секрет приложения. Для GIS-входа на фронтенде он **не нужен**.
- **ID token** — JWT от Google с полями `sub`, `email`, `name`, `aud`, `iss`, `exp`, `nonce` и т.д.
- **Аудитория (`aud`)** — для какого Client ID выпущен токен. Backend обязан проверить, что это его Client ID.
- **`sub`** — стабильный уникальный идентификатор Google-аккаунта. Именно его нужно хранить как связь с пользователем.
- **`email_verified`** — подтвердил ли Google email. Если `false`, вход лучше отклонить.
- **JWT приложения** — собственный токен, который backend выпускает после успешного входа.

---

## 2. Что уже используется в проекте

### Backend

Файлы:

- `back/WebApplication1/WebApplication1/Controllers/GoogleAuthController.cs` — приём Google credential, создание/поиск пользователя, выдача JWT, `/me`.
- `back/WebApplication1/WebApplication1/Program.cs` — настройка JWT Bearer, CORS, middleware.
- `back/WebApplication1/WebApplication1/Database/Entity/User.cs` — `GoogleSubject`, `Password` может быть `null`.
- `back/WebApplication1/WebApplication1/Database/AppDb.cs` — уникальный индекс по `GoogleSubject`.
- `back/WebApplication1/WebApplication1/Migrations/` — миграции EF Core.
- `back/WebApplication1/WebApplication1/WebApplication1.csproj` — пакеты.

Библиотека Google:

- `Google.Apis.Auth` (подключается через `Google.Apis.Auth.AspNetCore3`) — содержит `GoogleJsonWebSignature.ValidateAsync`.
- Именно `ValidateAsync` проверяет подпись Google ID token и возвращает `GoogleJsonWebSignature.Payload`.

Пакет `Google.Apis.Auth.AspNetCore3` в текущей схеме используется только ради `GoogleJsonWebSignature`. Middleware `AddGoogleOpenIdConnect` больше не нужен: он относится к серверному OAuth-редиректу и cookie-сессии.

### Frontend

- `front/public/google-auth-test.html` — тестовая страница для проверки контроллера.
- В рабочем фронте нужно добавить кнопку GIS и отправку `credential` на backend.

---

## 3. Настройка Google Cloud — один раз

1. Открой [Google Cloud Console](https://console.cloud.google.com/).
2. Создай или выбери проект.
3. **APIs & Services → OAuth consent screen**:
   - тип пользователей: External или Internal;
   - заполни название приложения, email поддержки;
   - если приложение в статусе **Testing**, добавь тестовые Google-аккаунты в **Test users**.
4. **APIs & Services → Credentials → Create credentials → OAuth client ID**.
5. Application type: **Web application**.
6. **Authorized JavaScript origins**:
   - для локальной разработки: `http://localhost:5173`
   - если открываешь через `127.0.0.1`, добавь и `http://127.0.0.1:5173`
   - для продакшена: полный HTTPS-origin фронта.
7. **Authorized redirect URIs** для GIS-варианта не требуются.
8. Скопируй **Client ID**.
9. **Client Secret для GIS не нужен.** Не храни его в репозитории.

Origin должен совпадать точно: протокол, хост и порт. `http://localhost:5173` и `http://localhost:5174` — разные origin. Если Vite запустился на другом порту, либо добавь его, либо запусти Vite строго на 5173:

```bash
cd front
npm run dev -- --port 5173 --strictPort
```

---

## 4. Backend: настройка

### 4.1. Пакеты

В проекте уже есть:

- `Microsoft.AspNetCore.Authentication.JwtBearer` — проверка JWT приложения;
- `System.IdentityModel.Tokens.Jwt` — создание JWT;
- `Google.Apis.Auth.AspNetCore3` — Google ID token.

### 4.2. Конфигурация JWT

Нужны параметры:

- `Jwt:Issuer` — кто выпустил JWT;
- `Jwt:Audience` — для кого JWT;
- `Jwt:Key` — секретный ключ длиной не менее 32 байт;
- `Jwt:ExpiresDays` — срок жизни токена.

`Jwt:Key` и пароль БД не должны лежать в `appsettings.Development.json` в git. Используй user-secrets:

```bash
cd back/WebApplication1
dotnet user-secrets init --project WebApplication1/WebApplication1.csproj
dotnet user-secrets set "Jwt:Key" "<случайный-ключ>" --project WebApplication1/WebApplication1.csproj
```

Сгенерировать ключ:

```bash
openssl rand -base64 48
```

Client ID не является секретом, но его тоже можно хранить в `appsettings.Development.json` или в user-secrets.

### 4.3. Модель пользователя

В `User`:

- `GoogleSubject` — nullable-строка, уникальный индекс;
- `Password` — nullable, потому что Google-пользователю пароль не нужен;
- `Email` — email из Google;
- `Username` — имя из Google или часть email до `@`.

Уникальный индекс настраивается в `AppDb.OnModelCreating`:

```csharp
modelBuilder.Entity<User>()
    .HasIndex(u => u.GoogleSubject)
    .IsUnique();
```

После изменения модели обязательно создай миграцию:

```bash
cd back/WebApplication1
dotnet ef migrations add AddUniqueGoogleSubject \
  --project WebApplication1/WebApplication1.csproj \
  --startup-project WebApplication1/WebApplication1.csproj
dotnet ef database update \
  --project WebApplication1/WebApplication1.csproj \
  --startup-project WebApplication1/WebApplication1.csproj
```

Проверь, что в новой миграции есть `CreateIndex(..., unique: true)`. PostgreSQL разрешает несколько `NULL` в уникальном индексе, поэтому пользователи без Google-привязки не мешают друг другу.

### 4.4. `Program.cs`

Схема:

- `AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(...)`;
- проверка `Issuer`, `Audience`, срока действия, подписи;
- `AddAuthorization()`;
- CORS для origin фронта;
- `UseCors` → `UseAuthentication` → `UseAuthorization`.

Порядок middleware важен: `UseAuthentication()` должен быть **до** `UseAuthorization()`.

### 4.5. Контроллер

Файл: `Controllers/GoogleAuthController.cs`.

Основные действия:

1. Принять `credential` (Google ID token).
2. Вызвать `GoogleJsonWebSignature.ValidateAsync`.
3. Проверить `EmailVerified` и email.
4. Найти `User` по `GoogleSubject`.
5. Если не нашли — найти по email и привязать `GoogleSubject`; если и такого нет — создать.
6. Выпустить JWT приложения.
7. Вернуть `{ token, user }`.

Критичный момент в поиске пользователя: `else` должен относиться к ветке поиска **по email**, а не к ветке `GoogleSubject`:

```csharp
var user = await _db.Users.FirstOrDefaultAsync(u => u.GoogleSubject == payload.Subject);

if (user is null)
{
    user = await _db.Users.FirstOrDefaultAsync(u => u.Email == payload.Email);

    if (user is null)
    {
        user = new User
        {
            Id = Guid.NewGuid(),
            Email = payload.Email,
            GoogleSubject = payload.Subject,
            Username = payload.Name ?? payload.Email.Split('@')[0],
            Password = null,
        };
        _db.Users.Add(user);
    }
    else
    {
        user.GoogleSubject = payload.Subject;
        user.Email = payload.Email;
    }
}
```

Эндпоинты:

- `POST /api/GoogleAuth/google` — вход/регистрация, тело `{ "credential": "..." }`;
- `GET /api/GoogleAuth/me` — профиль по `Authorization: Bearer <JWT>`.

Ответ входа:

```json
{
  "token": "jwt-приложения",
  "user": {
    "id": "guid",
    "username": "Имя",
    "email": "user@example.com"
  }
}
```

---

## 5. Frontend: как получить credential

Минимальный сценарий:

1. Подключить скрипт Google Identity Services:

```html
<script src="https://accounts.google.com/gsi/client"></script>
```

2. Инициализировать с Client ID:

```js
google.accounts.id.initialize({
  client_id: 'YOUR_CLIENT_ID',
  callback: (response) => {
    // response.credential — Google ID token
    sendToBackend(response.credential);
  },
});
```

3. Отрисовать кнопку:

```js
google.accounts.id.renderButton(document.getElementById('google-btn'), {
  theme: 'outline',
  size: 'large',
  text: 'signin_with',
});
```

4. Отправить `credential` на backend:

```js
await fetch('https://localhost:7032/api/GoogleAuth/google', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ credential: response.credential }),
});
```

5. Полученный JWT сохранить и добавлять в защищённые запросы:

```js
fetch('https://localhost:7032/api/GoogleAuth/me', {
  headers: { Authorization: `Bearer ${jwt}` },
});
```

### Тестовая страница

Открой:

```text
http://localhost:5173/google-auth-test.html
```

Что она проверяет:

- кнопку Google Identity Services;
- `POST /api/GoogleAuth/google`;
- JWT и его payload;
- `GET /api/GoogleAuth/me`;
- ошибки CORS и сети.

Backend для неё должен работать на `https://localhost:7032`, а Vite — на `http://localhost:5173`.

---

## 6. Типичные ошибки

| Ошибка | Причина | Решение |
|---|---|---|
| `origin_mismatch` | Origin страницы не указан в Google Cloud | Добавить точный origin в **Authorized JavaScript origins**; проверить порт и `localhost`/`127.0.0.1` |
| `redirect_uri_mismatch` | Используется серверный OAuth-редирект, а redirect URI не совпадает | Для GIS не нужен; для серверного flow добавить точный URI в Console |
| CORS error | Backend не разрешает origin фронта | Добавить origin Vite в CORS-политику; не путать порт |
| 401 на `/me` | Нет/просрочен JWT, неверный `Authorization` | Проверить `Bearer <token>`, срок жизни, `Jwt:Key/Issuer/Audience` |
| `InvalidJwtException` в контроллере | Google ID token просрочен/подделан/для другого Client ID | Использовать свежий credential и правильный Client ID |
| Google-кнопка не появляется | Неверный Client ID или origin | Проверить Client ID в Console и инициализации; открыть через Vite, не `file://` |
| HTTPS warning | Локальный ASP.NET-сертификат не доверен | Принять сертификат `https://localhost:7032` в браузере или доверять dev-сертификату |
| `invalid_grant` | Код/токен уже использован или истёк | Получить новый credential/код |

---

## 7. Чек-лист проверки

- [ ] Backend собирается: `dotnet build`.
- [ ] `Jwt:Key` задан через user-secrets.
- [ ] `Jwt:Key`, `Google:ClientSecret` и пароль БД не лежат в git.
- [ ] В Google Cloud добавлен точный origin фронта.
- [ ] Есть миграция с уникальным индексом `GoogleSubject`.
- [ ] В базе нет дублей `GoogleSubject`.
- [ ] Кнопка Google входа открывается на `http://localhost:5173`.
- [ ] `POST /api/GoogleAuth/google` возвращает `token` и `user`.
- [ ] `/api/GoogleAuth/me` возвращает пользователя с Bearer.
- [ ] Второй вход с тем же Google-аккаунтом возвращает того же пользователя.
- [ ] Повторный вход с того же `sub` не создаёт дубль.
- [ ] CORS разрешает только нужный origin.
- [ ] В продакшене используются HTTPS, настоящий origin и отдельный секрет.

---

## 8. Безопасность и ограничения

- Проверяй `aud` Google ID token; `ValidateAsync` получает `Audience`.
- Проверяй `EmailVerified`.
- Не используй Google ID token как сессионный токен API.
- Не храни app JWT в `localStorage` без необходимости: это повышает риск XSS. Для простого теста допустимо, для продакшена лучше память + refresh-cookie.
- Не привязывай Google-аккаунт к существующему email-пользователю без доверия к email: если у тебя появится парольная регистрация, нужно сначала проверять подтверждение email.
- JWT нельзя отозвать — либо короткий срок жизни, либо `jti`/blacklist/version в БД.
- Для продакшена добавь rate limiting на вход и стабильный HTTPS-origin.

---

## 9. Карта файлов

```text
back/WebApplication1/WebApplication1/
├── Controllers/GoogleAuthController.cs   # вход и /me
├── Program.cs                            # JWT, CORS, middleware
├── Database/Entity/User.cs               # GoogleSubject, nullable Password
├── Database/AppDb.cs                     # уникальный индекс
├── Migrations/                           # EF-миграции
└── appsettings.Development.json          # локальные настройки (без секретов!)

front/public/google-auth-test.html        # тестовая страница
docs/GOOGLE_AUTH.md                       # этот документ
```
