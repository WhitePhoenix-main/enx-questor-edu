# Подключение авторизации (CRUD + Identity)

## 1) NuGet
Добавьте пакеты в проект **Web**:
- `Microsoft.AspNetCore.Identity.EntityFrameworkCore`
- `Microsoft.AspNetCore.Identity.UI`
- `Microsoft.EntityFrameworkCore` и провайдер (например, `Microsoft.EntityFrameworkCore.Npgsql`)

## 2) Program.cs (минимальные изменения)
```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Web.Authorization;
using Web.Identity;

var builder = WebApplication.CreateBuilder(args);

// --- DB (Identity) ---
var conn = builder.Configuration.GetConnectionString("Default");
builder.Services.AddDbContext<AppIdentityDbContext>(opt => opt.UseNpgsql(conn));

// --- Identity ---
builder.Services
    .AddIdentity<ApplicationUser, ApplicationRole>(opt =>
    {
        opt.Password.RequireDigit = false;
        opt.Password.RequireUppercase = false;
        opt.Password.RequireNonAlphanumeric = false;
        opt.Password.RequiredLength = 6;
    })
    .AddEntityFrameworkStores<AppIdentityDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, o =>
    {
        o.LoginPath = "/Identity/Account/Login";
        o.LogoutPath = "/Identity/Account/Logout";
        o.AccessDeniedPath = "/Identity/Account/Login";
    });

// --- Razor Pages + CRUD-политики ---
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin", "crud:read"); // к админке доступ только авторизованным
    options.Conventions.AuthorizePage("/Attempts/Play");        // пример защиты страницы
});
builder.Services.AddCrudPolicies(); // регистрирует политики crud:create/read/update/delete

// --- CORS/SignalR/Controllers ---
// ... (оставьте как было у вас)

var app = builder.Build();

// --- Pipeline ---
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();
app.MapHub<Api.Hubs.MachineStatusHub>("/hubs/status"); // если у вас есть

// Seed dev Admin/roles
await Web.Identity.IdentitySeeder.SeedAsync(app.Services);

app.Run();
```

## 3) _Layout: вставьте блок входа/выхода
Вставьте в навбар `@await Html.PartialAsync("_LoginPartial")`.
Файл лежит в `Pages/Shared/_LoginPartial.cshtml`.

## 4) CRUD-политики
На страницы/обработчики повесьте атрибуты:
```csharp
[Authorize(Policy = Web.Authorization.CrudPolicies.Create)]
[Authorize(Policy = Web.Authorization.CrudPolicies.Read)]
[Authorize(Policy = Web.Authorization.CrudPolicies.Update)]
[Authorize(Policy = Web.Authorization.CrudPolicies.Delete)]
```

> Роль **Admin** получает все права автоматически. Остальным можно выдавать клеймы `perm: crud:create|read|update|delete`.
```
