using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Achievements;
using Domain.Courses;
using Domain.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.Persistence;

public static class DataSeeder
{
    /// <summary>
    /// Сидит доменные данные. Identity-юзеров/ролей НЕ трогаем.
    /// teacherId — Id пользователя-преподавателя, которому будут принадлежать сценарии.
    /// </summary>
    public static async Task SeedAsync(IServiceProvider sp, string teacherId, CancellationToken ct = default)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // =========================
        // 1) Courses (upsert by Slug)
        // =========================
        var courseSeeds = new[]
        {
            new CourseSeed(
                title: "Курс: C# и ООП — быстрый старт",
                slug: "cs-oop-starter",
                description: "Базовые конструкции C#, ООП, интерфейсы, исключения. Коротко и по делу.",
                tags: "csharp,oop,starter"),

            new CourseSeed(
                title: "Курс: ASP.NET Core Razor Pages",
                slug: "aspnet-razor-pages",
                description: "Razor Pages от маршрутизации до валидации и Identity. Практика на небольших сценариях.",
                tags: "aspnet,razorpages,web"),

            new CourseSeed(
                title: "Курс: EF Core + PostgreSQL",
                slug: "efcore-postgres",
                description: "Связи, миграции, запросы, производительность. То, что нужно для реального проекта.",
                tags: "efcore,postgres,db"),

            new CourseSeed(
                title: "Курс: Git + DevOps основы",
                slug: "git-devops-basics",
                description: "Ветки, PR, конфликт-резолв, Docker, CI/CD концепции.",
                tags: "git,docker,devops")
        };

        var coursesBySlug = await EnsureCoursesAsync(db, teacherId, courseSeeds, ct);

        // =========================
        // 2) Scenarios (Primary + Easier) linked to courses
        // =========================
        // Helpers for steps
        static string Md(string markdown) => JsonSerializer.Serialize(new { md = markdown });
        static string QSingle(string question, string[] options, string correct)
            => JsonSerializer.Serialize(new { question, options, correct });
        static string QMulti(string question, string[] options, string[] correct)
            => JsonSerializer.Serialize(new { question, options, correct });
        static string QShort(string prompt, string[] keywords)
            => JsonSerializer.Serialize(new { prompt, keywords });

        // ---- Course: C# & OOP ----
        {
            var courseId = coursesBySlug["cs-oop-starter"].Id;

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 1,
                primary: new ScenarioSeed(
                    title: "Типы, переменные и базовый синтаксис",
                    slug: "cs-types-basics",
                    passThresholdPercent: 80,
                    tags: "csharp,basics",
                    description: "Проверяем базовые типы, var, строки и простые конструкции."),
                easier: new ScenarioSeed(
                    title: "Типы и переменные (упрощённо)",
                    slug: "cs-types-basics-easy",
                    passThresholdPercent: 60,
                    tags: "csharp,basics",
                    description: "Упрощённые вопросы для закрепления базы."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## База C#\nТипы, `var`, строки, int/double/bool."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Какой тип у литерала `\"text\"`?",
                        new[] { "string", "char", "int" },
                        "string"), 5, "Типы", hint: "Строковый литерал — `string`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Что делает `var`?",
                        new[] { "Создаёт динамический тип", "Компилятор выводит тип из выражения", "Всегда делает object" },
                        "Компилятор выводит тип из выражения"), 5, "var", hint: "`var` — вывод типа компилятором."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Как безопасно сконкатенировать строку и число в C#?",
                        new[] { "interpolation", "string", "$\"" }), 5, "Строки",
                        hint: "Например: `$\"x={x}\"` (интерполяция)."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### Типы в C#\n`int`, `bool`, `string`, `double`."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Тип у `true`?",
                        new[] { "bool", "int", "string" },
                        "bool"), 5, "bool", hint: "`true/false` — это `bool`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "`var x = 10;` — какой тип у x?",
                        new[] { "int", "string", "dynamic" },
                        "int"), 5, "var", hint: "Компилятор выведет `int`."),
                },
                ct: ct);

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 2,
                primary: new ScenarioSeed(
                    title: "Классы, интерфейсы, инкапсуляция",
                    slug: "cs-oop-classes-interfaces",
                    passThresholdPercent: 80,
                    tags: "csharp,oop",
                    description: "Интерфейсы, модификаторы доступа и смысл инкапсуляции."),
                easier: new ScenarioSeed(
                    title: "ООП: классы и интерфейсы (упрощённо)",
                    slug: "cs-oop-classes-interfaces-easy",
                    passThresholdPercent: 60,
                    tags: "csharp,oop",
                    description: "Упрощённый вариант для закрепления."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## ООП\nИнкапсуляция, абстракция, интерфейсы."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Какой модификатор скрывает поле от внешнего кода?",
                        new[] { "public", "private", "internal" },
                        "private"), 5, "Доступ", hint: "`private` скрывает член класса."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Multi, QMulti(
                        "Что относится к контракту интерфейса?",
                        new[] { "Сигнатуры методов", "Реализация методов", "Свойства" },
                        new[] { "Сигнатуры методов", "Свойства" }), 5, "Интерфейс",
                        hint: "Интерфейс описывает контракт (сигнатуры/свойства), без реализации."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Своими словами: что такое инкапсуляция?",
                        new[] { "скры", "данн", "контрол" }), 5, "Инкапсуляция",
                        hint: "Скрытие деталей + контроль доступа к состоянию."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### ООП — кратко\nКласс хранит данные и поведение."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Интерфейс — это...",
                        new[] { "набор сигнатур", "готовая реализация", "таблица в БД" },
                        "набор сигнатур"), 5, "Интерфейс", hint: "Интерфейс — контракт (сигнатуры)."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "`private` нужен чтобы...",
                        new[] { "ускорить код", "скрыть детали от внешнего кода", "создать наследование" },
                        "скрыть детали от внешнего кода"), 5, "private", hint: "Это про инкапсуляцию/доступ."),
                },
                ct: ct);

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 3,
                primary: new ScenarioSeed(
                    title: "LINQ: основы запросов",
                    slug: "cs-linq-basics",
                    passThresholdPercent: 75,
                    tags: "csharp,linq",
                    description: "Where/Select/OrderBy и базовая работа с IEnumerable."),
                easier: new ScenarioSeed(
                    title: "LINQ (упрощённо)",
                    slug: "cs-linq-basics-easy",
                    passThresholdPercent: 55,
                    tags: "csharp,linq",
                    description: "Порог ниже, вопросы проще."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## LINQ\n`Where`, `Select`, `OrderBy`, отложенное выполнение."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Какой оператор LINQ фильтрует элементы?",
                        new[] { "Select", "Where", "OrderBy" },
                        "Where"), 5, "Where", hint: "`Where` — фильтрация."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Что делает `Select`?",
                        new[] { "Сортирует", "Проецирует (преобразует) элементы", "Удаляет дубликаты" },
                        "Проецирует (преобразует) элементы"), 5, "Select", hint: "`Select` — проекция."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Что такое отложенное выполнение в LINQ?",
                        new[] { "deferred", "выполн", "итерац" }), 5, "Deferred",
                        hint: "Запрос выполняется при перечислении (итерации), а не при создании."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### LINQ\nБыстрые операции с коллекциями."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Фильтрация — это...",
                        new[] { "Where", "Select", "Join" },
                        "Where"), 5, "Where", hint: "Фильтр — `Where`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Проекция — это...",
                        new[] { "Select", "OrderBy", "GroupBy" },
                        "Select"), 5, "Select", hint: "Проекция — `Select`."),
                },
                ct: ct);
        }

        // ---- Course: ASP.NET Razor Pages ----
        {
            var courseId = coursesBySlug["aspnet-razor-pages"].Id;

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 1,
                primary: new ScenarioSeed(
                    title: "Razor Pages: маршрутизация и handler-методы",
                    slug: "razor-routing-handlers",
                    passThresholdPercent: 80,
                    tags: "aspnet,razorpages",
                    description: "OnGet/OnPost и основы routing."),
                easier: new ScenarioSeed(
                    title: "Razor Pages: handlers (упрощённо)",
                    slug: "razor-routing-handlers-easy",
                    passThresholdPercent: 60,
                    tags: "aspnet,razorpages",
                    description: "Лёгкие вопросы на закрепление."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## Razor Pages\nHandler-методы: `OnGet`, `OnPost`, `OnGetX`."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Какой метод обычно обрабатывает GET?",
                        new[] { "OnPost", "OnGet", "OnPut" },
                        "OnGet"), 5, "GET", hint: "GET → `OnGet`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Для формы POST обычно используется...",
                        new[] { "OnGet", "OnPost", "OnDelete" },
                        "OnPost"), 5, "POST", hint: "POST → `OnPost`."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Как называется файл модели страницы для Index.cshtml?",
                        new[] { "IndexModel", ".cshtml.cs", "PageModel" }), 5, "PageModel",
                        hint: "Это `Index.cshtml.cs`, класс обычно `IndexModel : PageModel`."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### Handlers\n`OnGet` для GET, `OnPost` для POST."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "GET запрос → ...",
                        new[] { "OnGet", "OnPost", "OnPatch" },
                        "OnGet"), 5, "GET", hint: "GET → `OnGet`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "POST запрос → ...",
                        new[] { "OnGet", "OnPost", "OnOptions" },
                        "OnPost"), 5, "POST", hint: "POST → `OnPost`."),
                },
                ct: ct);

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 2,
                primary: new ScenarioSeed(
                    title: "Валидация и Model Binding",
                    slug: "razor-validation-binding",
                    passThresholdPercent: 75,
                    tags: "aspnet,validation",
                    description: "ModelState, DataAnnotations и связывание моделей."),
                easier: new ScenarioSeed(
                    title: "Валидация (упрощённо)",
                    slug: "razor-validation-binding-easy",
                    passThresholdPercent: 55,
                    tags: "aspnet,validation",
                    description: "Проще вопросы, ниже порог."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## Валидация\nDataAnnotations, `ModelState.IsValid`."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Где проверяют корректность модели после POST?",
                        new[] { "ModelState.IsValid", "ViewData.IsValid", "DbContext.IsValid" },
                        "ModelState.IsValid"), 5, "ModelState",
                        hint: "Обычно: `if(!ModelState.IsValid) return Page();`"),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Какой атрибут требует обязательное поле?",
                        new[] { "[Required]", "[Key]", "[NotMapped]" },
                        "[Required]"), 5, "Required", hint: "Для обязательного поля — `[Required]`."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Что такое model binding (своими словами)?",
                        new[] { "свя", "form", "query", "данн" }), 5, "Binding",
                        hint: "Это связывание входящих данных (форма/query/route) с параметрами/свойствами модели."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### ModelState\nПроверяем `ModelState.IsValid`."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Чтобы поле было обязательным, ставим...",
                        new[] { "[Required]", "[Key]", "[MaxLength]" },
                        "[Required]"), 5, "Required", hint: "`[Required]`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Условие корректности модели?",
                        new[] { "ModelState.IsValid", "ModelState.IsEmpty", "Model.IsValid()" },
                        "ModelState.IsValid"), 5, "Valid", hint: "Это `ModelState.IsValid`."),
                },
                ct: ct);

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 3,
                primary: new ScenarioSeed(
                    title: "Identity: роли и доступ",
                    slug: "identity-roles-access",
                    passThresholdPercent: 75,
                    tags: "aspnet,identity,security",
                    description: "Role-based access и основы авторизации."),
                easier: new ScenarioSeed(
                    title: "Identity: роли (упрощённо)",
                    slug: "identity-roles-access-easy",
                    passThresholdPercent: 55,
                    tags: "aspnet,identity",
                    description: "Базовые вопросы про роли."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## Identity\nРоли, политики, `[Authorize]`."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Атрибут для ограничения доступа?",
                        new[] { "[BindProperty]", "[Authorize]", "[ValidateAntiForgeryToken]" },
                        "[Authorize]"), 5, "Authorize",
                        hint: "Для доступа используется `[Authorize]`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Ограничение по роли в атрибуте обычно выглядит так:",
                        new[] { "[Authorize(Roles = \"Admin\")]", "[Authorize(Role = \"Admin\")]", "[Auth(Roles=\"Admin\")]" },
                        "[Authorize(Roles = \"Admin\")]"), 5, "Roles",
                        hint: "Правильный параметр — `Roles`."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Как в коде проверить, что пользователь в роли Admin?",
                        new[] { "IsInRole", "Admin" }), 5, "IsInRole",
                        hint: "Например: `User.IsInRole(\"Admin\")`."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### Роли\nРоли помогают разделять доступ."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Для доступа на страницу ставят...",
                        new[] { "[Authorize]", "[Route]", "[FromBody]" },
                        "[Authorize]"), 5, "Authorize", hint: "`[Authorize]`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Проверка роли в коде:",
                        new[] { "User.IsInRole(\"Admin\")", "User.HasRole(\"Admin\")", "User.Role(\"Admin\")" },
                        "User.IsInRole(\"Admin\")"), 5, "IsInRole", hint: "Это стандартная проверка."),
                },
                ct: ct);
        }

        // ---- Course: EF Core + Postgres ----
        {
            var courseId = coursesBySlug["efcore-postgres"].Id;

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 1,
                primary: new ScenarioSeed(
                    title: "Миграции EF Core: зачем и как",
                    slug: "efcore-migrations-why",
                    passThresholdPercent: 80,
                    tags: "efcore,migrations",
                    description: "Создание и применение миграций, смысл snapshot."),
                easier: new ScenarioSeed(
                    title: "Миграции EF Core (упрощённо)",
                    slug: "efcore-migrations-why-easy",
                    passThresholdPercent: 60,
                    tags: "efcore,migrations",
                    description: "Вопросы проще, порог ниже."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## Миграции\nВерсионируют схему БД вместе с кодом."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Команда для создания миграции обычно:",
                        new[] { "dotnet ef migrations add Init", "dotnet ef db add Init", "dotnet ef add migration Init" },
                        "dotnet ef migrations add Init"), 5, "Команда", hint: "Используется `dotnet ef migrations add <Name>`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Команда для применения миграций:",
                        new[] { "dotnet ef database update", "dotnet ef migrations run", "dotnet ef db up" },
                        "dotnet ef database update"), 5, "Update", hint: "Это `dotnet ef database update`."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Зачем нужен snapshot в EF Core?",
                        new[] { "сним", "модел", "схем" }), 5, "Snapshot",
                        hint: "Снимок текущей модели, чтобы EF мог корректно вычислять diff в следующих миграциях."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### Миграции\nЭто история изменений БД."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Создать миграцию:",
                        new[] { "dotnet ef migrations add Name", "dotnet ef database update", "dotnet ef scaffold" },
                        "dotnet ef migrations add Name"), 5, "Add", hint: "Команда `migrations add`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Применить миграции:",
                        new[] { "dotnet ef database update", "dotnet ef migrations add", "dotnet ef drop db" },
                        "dotnet ef database update"), 5, "Update", hint: "Команда `database update`."),
                },
                ct: ct);

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 2,
                primary: new ScenarioSeed(
                    title: "Связи: one-to-many и many-to-many",
                    slug: "efcore-relations",
                    passThresholdPercent: 75,
                    tags: "efcore,relations",
                    description: "Навигации, FK, join-таблицы."),
                easier: new ScenarioSeed(
                    title: "Связи EF Core (упрощённо)",
                    slug: "efcore-relations-easy",
                    passThresholdPercent: 55,
                    tags: "efcore,relations",
                    description: "Лёгкий вариант."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## Связи\nFK, навигационные свойства, коллекции."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "One-to-many: у родителя обычно...",
                        new[] { "Одна ссылка на ребёнка", "Коллекция детей", "Нет навигации" },
                        "Коллекция детей"), 5, "1..N", hint: "У родителя — коллекция детей."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Many-to-many обычно реализуется через...",
                        new[] { "одну колонку", "join-таблицу", "jsonb" },
                        "join-таблицу"), 5, "M..M", hint: "Обычно через таблицу связей (join)."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Что такое foreign key?",
                        new[] { "внеш", "ключ", "ссыл" }), 5, "FK",
                        hint: "Внешний ключ — ссылка на запись в другой таблице."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### Связи\nFK — внешний ключ."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Foreign key — это...",
                        new[] { "внешний ключ", "индекс", "триггер" },
                        "внешний ключ"), 5, "FK", hint: "FK = внешний ключ."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Many-to-many чаще всего...",
                        new[] { "join-таблица", "enum", "view" },
                        "join-таблица"), 5, "Join", hint: "Join-таблица."),
                },
                ct: ct);

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 3,
                primary: new ScenarioSeed(
                    title: "Производительность запросов: Include и AsNoTracking",
                    slug: "efcore-performance",
                    passThresholdPercent: 75,
                    tags: "efcore,performance",
                    description: "Tracking, eager loading и типовые оптимизации."),
                easier: new ScenarioSeed(
                    title: "EF Core performance (упрощённо)",
                    slug: "efcore-performance-easy",
                    passThresholdPercent: 55,
                    tags: "efcore,performance",
                    description: "База на закрепление."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## Оптимизация\n`AsNoTracking` для read-only, аккуратно с `Include`."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Что делает AsNoTracking()?",
                        new[] { "Отключает отслеживание сущностей", "Включает lazy-loading", "Удаляет кэш" },
                        "Отключает отслеживание сущностей"), 5, "Tracking",
                        hint: "Read-only выборки часто делают с `AsNoTracking()`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Для загрузки связанных данных одним запросом часто используют...",
                        new[] { "Include", "SelectMany", "AddRange" },
                        "Include"), 5, "Include", hint: "`Include` — eager loading."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Почему чрезмерные Include могут быть плохими?",
                        new[] { "раздув", "join", "много", "данн" }), 5, "Include",
                        hint: "Много JOIN → большие результаты/дубли/нагрузка."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### Быстро\n`AsNoTracking` — для чтения. `Include` — для связей."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Read-only запросы лучше делать с...",
                        new[] { "AsNoTracking()", "SaveChanges()", "EnsureCreated()" },
                        "AsNoTracking()"), 5, "NoTracking", hint: "`AsNoTracking()`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Связи загружают через...",
                        new[] { "Include", "Update", "Remove" },
                        "Include"), 5, "Include", hint: "`Include`."),
                },
                ct: ct);
        }

        // ---- Course: Git + DevOps ----
        {
            var courseId = coursesBySlug["git-devops-basics"].Id;

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 1,
                primary: new ScenarioSeed(
                    title: "Git: коммиты, ветки, merge",
                    slug: "git-commits-branches-merge",
                    passThresholdPercent: 80,
                    tags: "git",
                    description: "Квиз по базе Git: commit/branch/merge."),
                easier: new ScenarioSeed(
                    title: "Git база (упрощённо)",
                    slug: "git-commits-branches-merge-easy",
                    passThresholdPercent: 60,
                    tags: "git",
                    description: "Лёгкие вопросы для закрепления."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## Git\nКоммит, ветка, слияние."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Команда для создания коммита?",
                        new[] { "git push", "git commit", "git clone" },
                        "git commit"), 5, "Commit", hint: "`git commit -m \"msg\"`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Команда для создания новой ветки (базовый вариант)?",
                        new[] { "git branch <name>", "git merge <name>", "git tag <name>" },
                        "git branch <name>"), 5, "Branch", hint: "Либо `git branch`, либо `git checkout -b`."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Как посмотреть историю коммитов?",
                        new[] { "git log", "log" }), 5, "Log", hint: "Команда `git log`."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### Git\n`commit`, `branch`, `log`."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "История коммитов:",
                        new[] { "git log", "git add", "git init" },
                        "git log"), 5, "log", hint: "`git log`."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Коммит делают командой:",
                        new[] { "git commit", "git push", "git fetch" },
                        "git commit"), 5, "commit", hint: "`git commit`."),
                },
                ct: ct);

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 2,
                primary: new ScenarioSeed(
                    title: "Docker: образы и контейнеры",
                    slug: "docker-images-containers",
                    passThresholdPercent: 75,
                    tags: "docker,devops",
                    description: "База Docker: image vs container, Dockerfile."),
                easier: new ScenarioSeed(
                    title: "Docker база (упрощённо)",
                    slug: "docker-images-containers-easy",
                    passThresholdPercent: 55,
                    tags: "docker,devops",
                    description: "Порог ниже, вопросы проще."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## Docker\nОбраз → контейнер. Dockerfile описывает сборку образа."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Контейнер — это...",
                        new[] { "запущенный экземпляр образа", "git-репозиторий", "виртуальная машина Hyper-V" },
                        "запущенный экземпляр образа"), 5, "Container", hint: "Контейнер — runtime-инстанс image."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Файл для описания сборки образа:",
                        new[] { "Dockerfile", "docker-compose.yml", "appsettings.json" },
                        "Dockerfile"), 5, "Dockerfile", hint: "Dockerfile."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "Команда для запуска контейнера из образа (пример)?",
                        new[] { "docker run", "run" }), 5, "docker run", hint: "Например: `docker run -p 8080:80 image`."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### Docker\nImage → Container."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "Dockerfile нужен чтобы...",
                        new[] { "описать сборку образа", "сохранить миграции", "создать роль" },
                        "описать сборку образа"), 5, "Dockerfile", hint: "Это про сборку image."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Контейнер — это...",
                        new[] { "запущенный образ", "архив", "пакет NuGet" },
                        "запущенный образ"), 5, "Container", hint: "Container = running image."),
                },
                ct: ct);

            await EnsureScenarioPairAsync(
                db, teacherId, courseId, order: 3,
                primary: new ScenarioSeed(
                    title: "CI/CD: базовые понятия",
                    slug: "cicd-basics",
                    passThresholdPercent: 75,
                    tags: "cicd,devops",
                    description: "Пайплайн, билд, тесты, деплой."),
                easier: new ScenarioSeed(
                    title: "CI/CD (упрощённо)",
                    slug: "cicd-basics-easy",
                    passThresholdPercent: 55,
                    tags: "cicd,devops",
                    description: "Самое простое по терминам."),
                primarySteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("## CI/CD\nCI: build+tests. CD: delivery/deploy."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "CI обычно означает...",
                        new[] { "Continuous Integration", "Central Interface", "Code Injection" },
                        "Continuous Integration"), 5, "CI", hint: "CI = Continuous Integration."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "Что чаще всего входит в CI-пайплайн?",
                        new[] { "Сборка и тесты", "Покупка домена", "Ручная установка драйверов" },
                        "Сборка и тесты"), 5, "Pipeline", hint: "Build + tests."),
                    ScenarioStep.Create(scId, 4, ScenarioStepType.ShortAnswer, QShort(
                        "В чём разница CD (delivery) и CD (deploy) в одном предложении?",
                        new[] { "delivery", "deploy", "выкат" }), 5, "CD",
                        hint: "Delivery — готовность релиза, Deploy — автоматическая выкладка в окружение."),
                },
                easierSteps: (scId) => new[]
                {
                    ScenarioStep.Create(scId, 1, ScenarioStepType.Text, Md("### CI/CD\nCI — интеграция. CD — доставка/деплой."), 0, "Теория"),
                    ScenarioStep.Create(scId, 2, ScenarioStepType.Single, QSingle(
                        "CI расшифровывается как...",
                        new[] { "Continuous Integration", "Continuous Internet", "Code Interface" },
                        "Continuous Integration"), 5, "CI", hint: "Continuous Integration."),
                    ScenarioStep.Create(scId, 3, ScenarioStepType.Single, QSingle(
                        "CD обычно связано с...",
                        new[] { "доставкой/деплоем", "дизайном", "документацией Word" },
                        "доставкой/деплоем"), 5, "CD", hint: "Delivery/Deploy."),
                },
                ct: ct);
        }

        // =========================
        // 3) Course materials (simple upsert per course by Title+Kind)
        // =========================
        foreach (var course in coursesBySlug.Values)
        {
            await EnsureCourseMaterialAsync(
                db, course.Id, sortOrder: 1, CourseMaterialKind.Article,
                title: "Конспект (кратко)",
                url: null,
                content: "Короткий конспект по ключевым понятиям курса.",
                durationMinutes: null,
                ct: ct);

            await EnsureCourseMaterialAsync(
                db, course.Id, sortOrder: 2, CourseMaterialKind.Video,
                title: "Видео-обзор по теме",
                url: "https://www.youtube.com/",
                content: "Посмотрите любой подходящий ролик и выпишите 3 ключевые идеи.",
                durationMinutes: 15,
                ct: ct);

            await EnsureCourseMaterialAsync(
                db, course.Id, sortOrder: 3, CourseMaterialKind.Link,
                title: "Документация / Reference",
                url: "https://learn.microsoft.com/",
                content: "Официальная документация (ориентир для углубления).",
                durationMinutes: null,
                ct: ct);
        }

        // =========================
        // 4) Achievements (upsert by Code)
        // =========================
        EnsureAchievement(db, "first_complete", "Первый шаг", new { type = "FirstCompletion" }, "Первое завершение сценария");
        EnsureAchievement(db, "three_completes", "Три в ряд", new { type = "CompleteScenarios", count = 3 }, "Завершите 3 сценария");
        EnsureAchievement(db, "perfect_test", "Идеал", new { type = "PerfectTest" }, "Пройдите тест без ошибок");
        EnsureAchievement(db, "first_course_complete", "Первый курс", new { type = "Manual" }, "Завершите первый курс");

        await db.SaveChangesAsync(ct);
    }

    // =========================
    // Helpers
    // =========================

    private sealed record CourseSeed(string title, string slug, string description, string tags);
    private sealed record ScenarioSeed(string title, string slug, int passThresholdPercent, string tags, string description);

    private static async Task<Dictionary<string, Course>> EnsureCoursesAsync(
        AppDbContext db,
        string teacherId,
        IReadOnlyCollection<CourseSeed> seeds,
        CancellationToken ct)
    {
        var slugs = seeds.Select(s => s.slug).ToArray();

        var existing = await db.Courses
            .Where(c => slugs.Contains(c.Slug))
            .ToListAsync(ct);

        var map = existing.ToDictionary(c => c.Slug, StringComparer.OrdinalIgnoreCase);

        foreach (var s in seeds)
        {
            if (map.ContainsKey(s.slug))
                continue;

            var course = Course.Create(
                title: s.title,
                slug: s.slug,
                authorId: teacherId,
                description: s.description,
                tags: s.tags,
                coverImageUrl: null);

            course.Publish(true);

            db.Courses.Add(course);
            map[s.slug] = course;
        }

        // сохраняем чтобы точно были Id и курс был доступен для привязки сценариев
        await db.SaveChangesAsync(ct);

        return map;
    }

    private static async Task EnsureScenarioPairAsync(
        AppDbContext db,
        string teacherId,
        Guid courseId,
        int order,
        ScenarioSeed primary,
        ScenarioSeed easier,
        Func<Guid, IEnumerable<ScenarioStep>> primarySteps,
        Func<Guid, IEnumerable<ScenarioStep>> easierSteps,
        CancellationToken ct)
    {
        // Primary
        var primaryEntity = await db.Scenarios.FirstOrDefaultAsync(s => s.Slug == primary.slug, ct);
        if (primaryEntity is null)
        {
            primaryEntity = Scenario.Create(
                primary.title,
                primary.slug,
                teacherId,
                1,
                primary.description,
                primary.tags,
                courseId: courseId);

            primaryEntity.AssignToCourse(courseId, order);
            primaryEntity.SetVariantPrimary();
            primaryEntity.SetPassThresholdPercent(primary.passThresholdPercent);
            primaryEntity.SetSteps(primarySteps(primaryEntity.Id).ToArray());
            primaryEntity.Publish(true);

            db.Scenarios.Add(primaryEntity);
            await db.SaveChangesAsync(ct);
        }
        else
        {
            // Если сценарий есть, но не привязан — привяжем (аккуратно)
            // (Если у вас запрещены изменения доменной сущности после публикации — можно убрать этот блок)
            primaryEntity.AssignToCourse(courseId, order);
            primaryEntity.SetVariantPrimary();
            primaryEntity.SetPassThresholdPercent(primary.passThresholdPercent);
            await db.SaveChangesAsync(ct);
        }

        // Easier
        var easierEntity = await db.Scenarios.FirstOrDefaultAsync(s => s.Slug == easier.slug, ct);
        if (easierEntity is null)
        {
            easierEntity = Scenario.Create(
                easier.title,
                easier.slug,
                teacherId,
                1,
                easier.description,
                easier.tags,
                courseId: courseId);

            easierEntity.AssignToCourse(courseId, order);
            easierEntity.SetVariantEasierOf(primaryEntity.Id);
            easierEntity.SetPassThresholdPercent(easier.passThresholdPercent);
            easierEntity.SetSteps(easierSteps(easierEntity.Id).ToArray());
            easierEntity.Publish(true);

            db.Scenarios.Add(easierEntity);
            await db.SaveChangesAsync(ct);
        }
        else
        {
            easierEntity.AssignToCourse(courseId, order);
            easierEntity.SetVariantEasierOf(primaryEntity.Id);
            easierEntity.SetPassThresholdPercent(easier.passThresholdPercent);
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task EnsureCourseMaterialAsync(
        AppDbContext db,
        Guid courseId,
        int sortOrder,
        CourseMaterialKind kind,
        string title,
        string? url,
        string content,
        int? durationMinutes,
        CancellationToken ct)
    {
        var exists = await db.CourseMaterials.AnyAsync(
            m => m.CourseId == courseId && m.Kind == kind && m.Title == title,
            ct);

        if (exists) return;

        var material = CourseMaterial.Create(
            courseId,
            sortOrder: sortOrder,
            kind: kind,
            title: title,
            url: url,
            content: content,
            durationMinutes: durationMinutes);

        db.CourseMaterials.Add(material);
        await db.SaveChangesAsync(ct);
    }

    private static void EnsureAchievement(
        AppDbContext db,
        string code,
        string title,
        object rule,
        string desc)
    {
        if (db.Achievements.Any(a => a.Code == code)) return;

        db.Achievements.Add(
            Achievement.Create(
                code,
                title,
                JsonSerializer.Serialize(rule),
                iconUrl: null,
                desc: desc));
    }
}
