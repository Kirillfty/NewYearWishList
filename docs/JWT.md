# JWT в NewYearWishList: добавление, генерация и проверка

Отдельная инструкция про JWT для backend `back/WebApplication1`.  
Google-вход описан в [GOOGLE_AUTH.md](./GOOGLE_AUTH.md).

## Что такое JWT в этом проекте

JWT (JSON Web Token) — подписанный токен, который backend выдаёт пользователю после входа через Google.

Схема:

```text
Google аккаунт
   │
   │ Google ID token (проверяется один раз)
   ▼
GoogleAuthController
   │ создаёт пользователя/находит его
   │ генерирует JWT приложения
   ▼
Frontend получает { token, user }
   │
   │ Authorization: Bearer <JWT>
   ▼
Защищённые контроллеры: [Authorize]
```

Важно:

- **Google ID token** и **JWT приложения** — разные токены.
- Google ID token подтверждает личность у Google.
- JWT приложения — это сессия в твоём API.
- JWT содержит claims, которые может прочитать любой, у кого есть токен, поэтому пароли и секреты в него класть нельзя.
- Подпись защищает токен от подмены, но не скрывает содержимое.

---

## 1. Пакеты

Нужны два пакета:

```bash
cd back/WebApplication1
dotnet add WebApplication1/WebApplication1.csproj package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add WebApplication1/WebApplication1.csproj package System.IdentityModel.Tokens.Jwt
```

В проекте уже есть:

- `Microsoft.AspNetCore.Authentication.JwtBearer` — проверка входящих JWT;
- `System.IdentityModel.Tokens.Jwt` — создание JWT;
- `Google.Apis.Auth.AspNetCore3` — проверка Google ID token.

Пакет `Microsoft.AspNetCore.Authentication.Google` и `Google.Apis.Auth.AspNetCore3` не нужны для JWT-сессии как middleware, но `Google.Apis.Auth` используется в контроллере для `GoogleJsonWebSignature`.

---

## 2. Настройки

Нужны четыре параметра:

| Параметр | Пример | Зачем |
|---|---|---|
| `Jwt:Issuer` | `NewYearWishList` | Кто выпустил токен |
| `Jwt:Audience` | `NewYearWishList.Web` | Для кого токен |
| `Jwt:Key` | случайная строка | Ключ подписи |
| `Jwt:ExpiresDays` | `7` | Срок жизни |

В `appsettings.json` можно хранить только несекретные параметры:

```json
{
  "Jwt": {
    "Issuer": "NewYearWishList",
    "Audience": "NewYearWishList.Web",
    "ExpiresDays": 7
  }
}
```

Ключ храни в user-secrets:

```bash
cd back/WebApplication1

dotnet user-secrets init --project WebApplication1/WebApplication1.csproj

openssl rand -base64 48

dotnet user-secrets set "Jwt:Key" "<вставь-сгенерированный-ключ>" \
  --project WebApplication1/WebApplication1.csproj
```

Ключ должен быть длинным: для HMAC-SHA256 нужен секрет минимум 32 байта.

Не храни `Jwt:Key` в git. Если он уже лежит в `appsettings.Development.json`, убери его оттуда и выпусти новый ключ.

---

## 3. Настройка проверки JWT в `Program.cs`

Нужно добавить JWT Bearer как схему аутентификации:

```csharp
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Не задан Jwt:Key");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "NewYearWishList";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "NewYearWishList.Web";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });

builder.Services.AddAuthorization();
```

Порядок middleware:

```csharp
app.UseCors("front");
app.UseAuthentication();   // разбирает JWT и заполняет HttpContext.User
app.UseAuthorization();    // проверяет [Authorize]
```

`UseAuthentication()` обязательно должен быть до `UseAuthorization()`. Если его нет, `[Authorize]` не увидит токен и будет отдавать `401`.

`ClockSkew` в одну минуту допускает небольшое расхождение часов между сервером и клиентом.

---

## 4. Генерация JWT

Лучше вынести генерацию в отдельный класс, например `Services/JwtTokenService.cs`:

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

public class JwtTokenService
{
    private readonly IConfiguration _config;

    public JwtTokenService(IConfiguration config)
    {
        _config = config;
    }

    public string CreateToken(Guid userId, string username, string email)
    {
        var key = _config["Jwt:Key"]
            ?? throw new InvalidOperationException("Не задан Jwt:Key");
        var issuer = _config["Jwt:Issuer"] ?? "NewYearWishList";
        var audience = _config["Jwt:Audience"] ?? "NewYearWishList.Web";
        var days = double.TryParse(_config["Jwt:ExpiresDays"], out var d) ? d : 7;

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim(ClaimTypes.Name, username),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddDays(days),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
```

Зарегистрируй сервис:

```csharp
builder.Services.AddScoped<JwtTokenService>();
```

Использование в `GoogleAuthController`:

```csharp
private readonly JwtTokenService _tokens;

public GoogleAuthController(AppDb db, IConfiguration config, JwtTokenService tokens)
{
    _db = db;
    _config = config;
    _tokens = tokens;
}
```

После поиска/создания пользователя:

```csharp
var token = _tokens.CreateToken(user.Id, user.Username, user.Email);

return Ok(new
{
    token,
    user = new { user.Id, user.Username, user.Email }
});
```

В текущей версии проекта генерация сделана приватным методом `CreateToken` внутри `GoogleAuthController`. Это рабочий вариант, но отдельный сервис удобнее: его можно использовать и в других способах входа.

---

## 5. Что кладём в JWT

Минимальный набор:

| Claim | Значение |
|---|---|
| `sub` | `User.Id` в виде строки |
| `email` | email |
| `name` | username |
| `jti` | уникальный ID токена |
| `iat` | время выпуска |
| `exp` | срок действия |

Не класть:

- пароль;
- Google `id_token`;
- Client Secret;
- лишние персональные данные;
- секретный ключ.

JWT — не шифрование. Любой, у кого есть токен, может увидеть его payload.

---

## 6. Защищённый endpoint

Пример:

```csharp
[Authorize]
[HttpGet("me")]
public async Task<IActionResult> Me()
{
    var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);

    if (!Guid.TryParse(rawId, out var userId))
        return Unauthorized();

    var user = await _db.Users.FindAsync(userId);
    return user is null
        ? Unauthorized()
        : Ok(new { user.Id, user.Username, user.Email });
}
```

`[Authorize]` означает: без валидного JWT метод не выполнится и вернётся `401`.

Если нужен публичный endpoint без проверки токена — ставь `[AllowAnonymous]`.

---

## 7. Как фронтенд использует JWT

После `POST /api/GoogleAuth/google` фронт получает:

```json
{
  "token": "eyJhbGciOiJIUzI1NiIs...",
  "user": {
    "id": "guid",
    "username": "Имя",
    "email": "user@example.com"
  }
}
```

Дальше каждый защищённый запрос:

```http
Authorization: Bearer eyJhbGciOiJIUzI1NiIs...
```

На фронте токен лучше хранить в памяти/Pinia, а не без нужды в `localStorage`: `localStorage` доступен при XSS. Для простого прототипа `localStorage` допустим, но это осознанный компромисс.

---

## 8. Проверка через curl

После получения Google credential:

```bash
curl -k -X POST https://localhost:7032/api/GoogleAuth/google \
  -H "Content-Type: application/json" \
  -d '{"credential":"<google-id-token>"}'
```

Затем:

```bash
curl -k https://localhost:7032/api/GoogleAuth/me \
  -H "Authorization: Bearer <jwt>"
```

`-k` нужен только для локального самоподписанного сертификата. В продакшене его быть не должно.

Без заголовка `Authorization` endpoint `/me` должен вернуть `401`.

---

## 9. Частые ошибки

| Ошибка | Причина | Что проверить |
|---|---|---|
| `401` на защищённом endpoint | Нет/битый/просрочен JWT | `Authorization: Bearer`, срок жизни, ключ |
| `401` даже со свежим токеном | Не совпадают issuer/audience/key | `Jwt:Issuer`, `Jwt:Audience`, `Jwt:Key` на выпуске и проверке |
| `[Authorize]` не работает | Нет `UseAuthentication()` | Порядок middleware |
| `sub` не находится | JWT mapping claim'ов | Проверить `ClaimTypes.NameIdentifier` и `sub`, при необходимости отключить `MapInboundClaims` |
| `Jwt:Key` не найден | Нет user-secrets/переменной | `dotnet user-secrets list` |
| Токен не отзывается после logout | JWT stateless | Короткий `exp`, blacklist/`jti`, версия токена |
| Токен утёк | Хранение в `localStorage`, XSS | HttpOnly-cookie/refresh, CSP, валидация ввода |
| Google credential отклонён | Это не JWT приложения | Google ID token проверяется в `GoogleAuthController`, а не JWT Bearer |

---

## 10. Безопасность

- Ключ подписи — только в user-secrets/секретах деплоя.
- Не используй один ключ для dev и production.
- Не кладите Google Client Secret в JWT.
- Для продакшена: HTTPS, короткий срок access-токена, аккуратная работа с refresh-токенами.
- JWT нельзя отозвать без серверного состояния. Если нужен logout всех сессий — храни `jti`/token version или используй refresh-сессии в БД.
- Не доверяй `userId` из тела запроса, если он не подтверждён токеном.
- Проверяй `aud`, `iss`, `exp` и подпись; не отключай эти проверки.
- Google ID token не используй как bearer для собственного API.

---

## 11. Что уже есть в проекте

- `Controllers/GoogleAuthController.cs` — `CreateToken`, `/google`, `/me`.
- `Program.cs` — `AddJwtBearer`.
- `appsettings.Development.json` — сейчас содержит `Jwt:Key`; это нужно перенести в user-secrets.
- `docs/GOOGLE_AUTH.md` — общая схема Google-входа.
- `front/public/google-auth-test.html` — тест получения Google credential и проверки JWT.
