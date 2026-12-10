# С#kurs — Система управления фитнес-центром и расписанием

Серверное приложение (ASP.NET Core Web API) для управления клиентами, тренерами, залами, учебными группами и расписанием занятий фитнес-центра.

---

## 1. Стек технологий и чем он обусловлен

| Технология | Что это | Почему выбрана |
| :--- | :--- | :--- |
| **C# / .NET 10** | Язык и платформа выполнения | Единый язык на всех слоях — от моделей сущностей до веб-API. Валидация данных в моделях (регулярные выражения в сеттерах свойств) отсекает некорректные данные до попадания в БД |
| **ASP.NET Core Web API** | Веб-фреймворк | Встроенный DI-контейнер, `IConfiguration` (`appsettings.json`), OpenAPI для документации и проверки HTTP-эндпоинтов |
| **ADO.NET (без ORM)** | Доступ к данным через `MySqlConnector` / `Microsoft.Data.Sqlite` | Прямой контроль над SQL-запросами и схемой БД через классы `DAO` в `Drivers/SQLite` и `Drivers/MariaDB` |
| **MariaDB + MySqlConnector** | Серверная СУБД | Полноценный сервер БД для эксплуатации: транзакции (InnoDB), внешние ключи, индексы, пул соединений и клонирование подключения |
| **SQLite + Microsoft.Data.Sqlite** | Встраиваемая СУБД | Локальная файловая БД (`fitness.db`) без установки сервера; потокобезопасный доступ синхронизируется через общий `Mutex` и `BEGIN EXCLUSIVE` |
| **Формат решения `.slnx`** | XML-описание решения | Нативный формат .NET SDK 9+/10 для связывания проектов `Common`, `SQLite`, `MariaDB` и `API` |

---

## 2. Архитектура ссылок и взаимодействие проектов

Решение состоит из 4 проектов в [API.slnx](API.slnx):
- `Common` — универсальные сущности (`Entity`) и контракты (`IDatabase`, `IClient`, `ISсhedule` и др.), полностью независимые от конкретной СУБД;
- `Drivers/SQLite` — библиотека-драйвер для SQLite со своим `DAO`;
- `Drivers/MariaDB` — библиотека-драйвер для MariaDB со своим `DAO`;
- `API` — веб-приложение, подключающее `Common`, `SQLite` и `MariaDB` через `<ProjectReference>` и работающее с выбранным драйвером через интерфейс `IDatabase`.

```mermaid
flowchart TD
    API["API (ASP.NET Core Web API)<br/>Program.cs (DI: IDatabase)"] -->|"ProjectReference"| Common["Common<br/>Entity + IDBUnits (IDatabase)"]
    API -->|"ProjectReference"| SQLite["Drivers/SQLite<br/>SqliteDatabase + DAO.cs"]
    API -->|"ProjectReference"| MariaDB["Drivers/MariaDB<br/>MariaDbDatabase + DAO.cs"]
    SQLite -->|"ProjectReference"| Common
    MariaDB -->|"ProjectReference"| Common
```

### Ссылки в `.csproj`
- [Common.csproj](Common/Common.csproj): без внешних пакетов и ссылок на другие проекты.
- [SQLite.csproj](Drivers/SQLite/SQLite.csproj):
  - `<ProjectReference Include="..\..\Common\Common.csproj" />`
  - `<PackageReference Include="Microsoft.Data.Sqlite" Version="10.0.13" />`
- [MariaDB.csproj](Drivers/MariaDB/MariaDB.csproj):
  - `<ProjectReference Include="..\..\Common\Common.csproj" />`
  - `<PackageReference Include="MySqlConnector" Version="2.6.2" />`
- [API.csproj](API/API.csproj):
  - `<ProjectReference Include="..\Common\Common.csproj" />`
  - `<ProjectReference Include="..\Drivers\SQLite\SQLite.csproj" />`
  - `<ProjectReference Include="..\Drivers\MariaDB\MariaDB.csproj" />`
  - `<PackageReference Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />`

---

## 3. Работа `DAO` в драйверах (`Drivers/SQLite/DAO.cs` и `Drivers/MariaDB/DAO.cs`)

В каждом драйвере реализован собственный потокобезопасный синглтон `DAO` (интегрированный из `DriverAPI-main` без собственного конфига — инициализируется строкой подключения из [appsettings.json](API/appsettings.json)):

- **В `Drivers/SQLite`**: [DAO.cs](Drivers/SQLite/DAO.cs) (`MyAPP.Drivers.SQLite.DAO`)
  - Инициализируется в конструкторе `SqliteDatabase(connectionString)` через `DAO.Initialize(connectionString)`.
  - Проверяет и создаёт директорию для файла БД (`EnsureDirectoryExists`).
  - Синхронизирует **все** операции с БД через общий `Mutex` (`WaitOne()` / `ReleaseMutex()`), открывает новое `SqliteConnection`, включает `PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;`, а операции изменения данных (`ExecuteNonQuery`) и инициализации таблиц (`ExecuteBatch`) оборачивает в `BEGIN EXCLUSIVE; ... COMMIT;`.
  - В `Release()` дожидается завершения текущей операции под `Mutex` и освобождает его (`_mutex.Dispose()`).
  - Все 9 классов в `Drivers/SQLite/Tables/` вызывают `DAO.Instance` напрямую (`ExecuteReader`, `ReadSingle`, `ExecuteScalar`, `Exists`, `ExecuteNonQuery`).
- **В `Drivers/MariaDB`**: [DAO.cs](Drivers/MariaDB/DAO.cs) (`MyAPP.Drivers.MariaDB.DAO`)
  - Инициализируется в конструкторе `MariaDbDatabase(...)` через `DAO.Initialize(...)` (хранит эталонное подключение `_prototypeConnection`).
  - Метод `EnsureDatabaseAndTables(...)` при вызове `Initialize()` сначала вызывает приватный `EnsureDatabaseExists()` (`CREATE DATABASE IF NOT EXISTS ...`), затем включает `SET FOREIGN_KEY_CHECKS = 1;` и создаёт все таблицы.
  - Каждый запрос клонирует эталонное соединение (`_prototypeConnection.Clone()`), открывает клон (используется пул соединений `MySqlConnector`), выполняет операцию и закрывает клон (без `Mutex`).
  - Все 9 классов в `Drivers/MariaDB/Tables/` вызывают `DAO.Instance` напрямую.

---

## 4. Куда и как идут соединения с БД

```mermaid
flowchart LR
    Config["API/appsettings.json<br/>Database:Provider + ConnectionString"] --> Prog["API/Program.cs<br/>выбор SqliteDatabase / MariaDbDatabase"]
    Prog -->|"Singleton IDatabase"| DI["DI-контейнер ASP.NET Core"]

    Prog -->|"SQLite"| SqliteDB["SqliteDatabase(connectionString)<br/>DAO.Initialize(connectionString)"]
    SqliteDB --> SqliteDAO["Drivers/SQLite/DAO.cs<br/>WaitOne() -> Open() + PRAGMA -> ReleaseMutex()"]
    SqliteDAO -->|"файл БД на диске"| SqliteFile[("fitness.db<br/>(рабочий каталог API)")]

    Prog -->|"MariaDB"| MariaDB["MariaDbDatabase(connectionString)<br/>DAO.Initialize(prototypeConnection)"]
    MariaDB -->|"Initialize(): DAO.EnsureDatabaseAndTables()"| MariaServer[("Сервер MariaDB / MySQL<br/>Server=localhost; Database=fitness")]
    MariaDB --> MariaDAO["Drivers/MariaDB/DAO.cs<br/>_prototypeConnection.Clone() -> Open()"]
    MariaDAO -->|"пул соединений MySqlConnector"| MariaServer
```

### Поток инициализации и завершения в `API/Program.cs`
1. [Program.cs](API/Program.cs) читает `Database:Provider` и `Database:Drivers:{Provider}:ConnectionString` из [appsettings.json](API/appsettings.json) (можно переопределить через переменные окружения, например `Database__Provider=MariaDB`).
2. Создаёт `SqliteDatabase` или `MariaDbDatabase` как `IDatabase` (внутри конструктора драйвер вызывает `DAO.Initialize(...)`).
3. Регистрирует экземпляр в DI: `builder.Services.AddSingleton<IDatabase>(database);`.
4. Вызывает `database.Initialize()` до приёма HTTP-запросов (создаёт БД при необходимости и все 9 таблиц).
5. На `app.Lifetime.ApplicationStopping` вызывает `database.Release()`, что освобождает ресурсы `DAO` (`Mutex` у SQLite / `_prototypeConnection` у MariaDB).

---

## 5. Структура проекта

```text
C-KURS-main/
├── API.slnx                               # Решение: связывает все 4 проекта
├── README.md                              # Документация проекта, DAO и соединений
├── PROJECT_MAP.md                         # Карта компонентов, ER-схема БД и статус по ТЗ
│
├── Common/                                # [Слой абстракций и моделей] (без зависимостей от СУБД)
│   ├── Common.csproj
│   ├── MyDataBase.db
│   └── DB/
│       ├── Entity/                        # 9 моделей-сущностей с Regex-валидацией
│       └── IDBUnits/                      # IDatabase + 9 интерфейсов таблиц
│
├── Drivers/                               # [Слой драйверов СУБД]
│   ├── MariaDB/
│   │   ├── MariaDB.csproj                 # Ссылка на Common + MySqlConnector
│   │   ├── DAO.cs                         # Синглтон доступа к данным (Clone, EnsureDatabaseExists)
│   │   ├── MariaDbDatabase.cs             # Реализация IDatabase на MariaDB
│   │   └── Tables/                        # 9 реализаций интерфейсов IDBUnits (через DAO.Instance)
│   └── SQLite/
│       ├── SQLite.csproj                  # Ссылка на Common + Microsoft.Data.Sqlite
│       ├── DAO.cs                         # Синглтон доступа к данным (Mutex + BEGIN EXCLUSIVE)
│       ├── SqliteDatabase.cs              # Реализация IDatabase на SQLite
│       └── Tables/                        # 9 реализаций интерфейсов IDBUnits (через DAO.Instance)
│
└── API/                                   # [Веб-слой]
    ├── API.csproj                         # Ссылки на Common, SQLite и MariaDB
    ├── Program.cs                         # Выбор драйвера из appsettings.json, DI (IDatabase), Initialize/Release
    ├── appsettings.json                   # Database:Provider и ConnectionString драйверов
    ├── appsettings.Development.json
    ├── API.http
    └── Properties/launchSettings.json
```

Подробнее о таблицах, ER-диаграмме и статусе по ТЗ — в [PROJECT_MAP.md](PROJECT_MAP.md).

---

## 6. Сборка и запуск

```powershell
dotnet build API.slnx        # собирает Common, SQLite, MariaDB и API
dotnet run --project API     # запускает веб-API с драйвером из API/appsettings.json
```

Для переключения на MariaDB измените `"Provider": "MariaDB"` и строку подключения в `API/appsettings.json` (или передайте переменную окружения `Database__Provider=MariaDB`).

OpenAPI (в среде Development): `https://localhost:7043/openapi/v1.json` / `http://localhost:5205/openapi/v1.json`.
