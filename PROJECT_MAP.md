# Карта проекта «С#kurs» (Система управления фитнес-центром и расписанием)

---

## 1. Архитектура решения

Решение (`API.slnx`) состоит из 4 проектов. `API`, `SQLite` и `MariaDB` ссылаются на `Common`, а `API` также имеет статические ссылки (`<ProjectReference>`) на `SQLite` и `MariaDB`, выбирая нужную реализацию `IDatabase` по настройкам из [appsettings.json](API/appsettings.json).

```mermaid
graph TD
    API["API (ASP.NET Core Web API)"] -->|"ProjectReference"| Common["Common (Общая библиотека)"]
    API -->|"ProjectReference"| SQLite["Drivers/SQLite"]
    API -->|"ProjectReference"| MariaDB["Drivers/MariaDB"]
    SQLite -->|"ProjectReference"| Common
    MariaDB -->|"ProjectReference"| Common

    subgraph Common ["Common.csproj"]
        Entities["Entity (9 моделей данных с валидацией)"]
        Interfaces["IDBUnits (IDatabase + 9 интерфейсов репозиториев)"]
    end

    subgraph Drivers ["Drivers/*"]
        SQLiteImpl["SqliteDatabase : IDatabase + DAO.cs (Mutex)"]
        MariaImpl["MariaDbDatabase : IDatabase + DAO.cs (Clone)"]
    end

    subgraph WebAPI ["API.csproj"]
        Config["appsettings.json (Database:Provider / ConnectionString)"]
        Pipeline["Program.cs (выбор драйвера, DI: IDatabase, Initialize/Release)"]
    end
```

---

## 2. Структура файлов и проектов

```text
C-KURS-main/
├── API.slnx                                            # Файл решения .NET (4 проекта)
├── README.md                                           # Документация проекта, DAO и потоков соединений
├── PROJECT_MAP.md                                      # Карта компонентов и ER-диаграмма
│
├── Common/                                             # [Слой абстракций и моделей]
│   ├── Common.csproj                                   # Без ссылок на СУБД и внешние пакеты
│   ├── MyDataBase.db
│   └── DB/
│       ├── Entity/                                     # Модели сущностей БД с Regex-валидацией
│       │   ├── ClassType.cs                            # Тип занятия (йога, кроссфит и т.д.)
│       │   ├── Client.cs                               # Клиент (ФИО, телефон, адрес)
│       │   ├── GroupMembers.cs                         # Членство клиента в группе (M:N)
│       │   ├── Room.cs                                 # Зал/помещение (название, тип зала)
│       │   ├── RoomClassCompatibility.cs               # Совместимость зала и занятия (M:N)
│       │   ├── StudyGroup.cs                           # Учебная группа
│       │   ├── Sсhedule.cs                             # Расписание (дата, время, зал, группа, тренер, занятие)
│       │   ├── Trainer.cs                              # Тренер (ФИО, телефон, паспорт, дата рождения)
│       │   └── TrainerSpeciality.cs                    # Квалификация тренера (M:N с типами занятий)
│       │
│       └── IDBUnits/                                   # Контракты доступа к данным
│           ├── IDatabase.cs                            # Единый интерфейс драйвера БД (9 репозиториев, TestConnection, Initialize, Release)
│           ├── IClassType.cs                           # Контракт операций для типов занятий
│           ├── IClient.cs                              # Контракт операций для клиентов
│           ├── IGroupMembers.cs                        # Контракт операций для состава групп
│           ├── IRoom.cs                                # Контракт операций для залов
│           ├── IRoomClassCompatibility.cs              # Контракт операций совместимости залов
│           ├── IStudyGroup.cs                          # Контракт операций для учебных групп
│           ├── ISсhedule.cs                            # Контракт операций для расписания
│           ├── ITrainer.cs                             # Контракт операций для тренеров
│           └── ITrainerSpeciality.cs                   # Контракт операций для специальностей тренеров
│
├── Drivers/                                            # [Слой драйверов СУБД]
│   ├── MariaDB/
│   │   ├── MariaDB.csproj                              # Ссылка на Common, MySqlConnector, EnableDynamicLoading=true
│   │   ├── DAO.cs                                      # Синглтон DAO для MariaDB (клонирование MySqlConnection)
│   │   ├── MariaDbDatabase.cs                          # Реализация IDatabase, Initialize, Release
│   │   └── Tables/
│   │       ├── MariaDbClassTypes.cs
│   │       ├── MariaDbClients.cs
│   │       ├── MariaDbGroupMembers.cs
│   │       ├── MariaDbRoomClassCompatibility.cs
│   │       ├── MariaDbRooms.cs
│   │       ├── MariaDbSchedule.cs
│   │       ├── MariaDbStudyGroups.cs
│   │       ├── MariaDbTrainers.cs
│   │       └── MariaDbTrainerSpecialities.cs
│   └── SQLite/
│       ├── SQLite.csproj                               # Ссылка на Common, Microsoft.Data.Sqlite, EnableDynamicLoading=true
│       ├── DAO.cs                                      # Синглтон DAO для SQLite под защитой Mutex и BEGIN EXCLUSIVE
│       ├── SqliteDatabase.cs                           # Реализация IDatabase, Initialize, Release
│       └── Tables/
│           ├── SqliteClassTypes.cs
│           ├── SqliteClients.cs
│           ├── SqliteGroupMembers.cs
│           ├── SqliteRoomClassCompatibility.cs
│           ├── SqliteRooms.cs
│           ├── SqliteSchedule.cs
│           ├── SqliteStudyGroups.cs
│           ├── SqliteTrainers.cs
│           └── SqliteTrainerSpecialities.cs
│
└── API/                                                # [Слой веб-сервиса]
    ├── API.csproj                                      # Ссылки на Common, SQLite и MariaDB
    ├── Program.cs                                      # Выбор драйвера по конфигу, регистрация IDatabase, Initialize/Release, OpenAPI
    ├── appsettings.json                                # Конфигурация Database:Provider и ConnectionString (SQLite / MariaDB)
    ├── appsettings.Development.json
    ├── API.http                                        # Файл для тестирования HTTP-запросов
    └── Properties/launchSettings.json
```

---

## 3. Схема базы данных (ER-Диаграмма)

```mermaid
erDiagram
    Clients ||--o{ GroupMembers : "состоит в"
    StudyGroups ||--o{ GroupMembers : "включает"

    StudyGroups ||--o{ Schedule : "занятие для группы"
    Trainers ||--o{ Schedule : "ведет тренер"
    Rooms ||--o{ Schedule : "проходит в зале"
    ClassTypes ||--o{ Schedule : "тип программы"

    Trainers ||--o{ TrainerSpecialities : "имеет квалификацию"
    ClassTypes ||--o{ TrainerSpecialities : "квалификация по занятию"

    Rooms ||--o{ RoomClassCompatibility : "подходит для"
    ClassTypes ||--o{ RoomClassCompatibility : "требования к залу"

    Clients {
        int ClientID PK
        varchar FullName
        varchar PhoneNumber "nullable"
        varchar Adress
    }

    GroupMembers {
        int GroupMembersID PK
        int GroupID FK
        int ClientID FK
    }

    StudyGroups {
        int GroupID PK
        varchar GroupName
    }

    Schedule {
        int ScheduleID PK
        date Day
        time TimeSlot
        int RoomID FK
        int GroupID FK
        int TrainerID FK
        int ClassTypesID FK
    }

    Rooms {
        int RoomID PK
        varchar RoomName
        varchar RoomType
    }

    RoomClassCompatibility {
        int RoomClassCompatibilityID PK
        int RoomID FK
        int ClassTypesID FK
    }

    ClassTypes {
        int ClassTypesID PK
        varchar ClassName "INDEX"
    }

    Trainers {
        int TrainerID PK
        varchar FullName
        varchar PhoneNumber
        varchar PassportData
        datetime DateBirth
    }

    TrainerSpecialities {
        int TrainerSpecialitiesID PK
        int TrainerID FK
        int ClassTypesID FK
    }
```

---

## 4. Сводная таблица компонентов

| Сущность БД | Модель (`Entity`) | Интерфейс (`IDBUnits`) | Драйвер SQLite | Драйвер MariaDB |
| :--- | :--- | :--- | :--- | :--- |
| **Clients** | [Client](Common/DB/Entity/Client.cs) | [IClient](Common/DB/IDBUnits/IClient.cs) | [SqliteClients](Drivers/SQLite/Tables/SqliteClients.cs) | [MariaDbClients](Drivers/MariaDB/Tables/MariaDbClients.cs) |
| **StudyGroups** | [StudyGroup](Common/DB/Entity/StudyGroup.cs) | [IStudyGroup](Common/DB/IDBUnits/IStudyGroup.cs) | [SqliteStudyGroups](Drivers/SQLite/Tables/SqliteStudyGroups.cs) | [MariaDbStudyGroups](Drivers/MariaDB/Tables/MariaDbStudyGroups.cs) |
| **GroupMembers** | [GroupMembers](Common/DB/Entity/GroupMembers.cs) | [IGroupMembers](Common/DB/IDBUnits/IGroupMembers.cs) | [SqliteGroupMembers](Drivers/SQLite/Tables/SqliteGroupMembers.cs) | [MariaDbGroupMembers](Drivers/MariaDB/Tables/MariaDbGroupMembers.cs) |
| **Trainers** | [Trainer](Common/DB/Entity/Trainer.cs) | [ITrainer](Common/DB/IDBUnits/ITrainer.cs) | [SqliteTrainers](Drivers/SQLite/Tables/SqliteTrainers.cs) | [MariaDbTrainers](Drivers/MariaDB/Tables/MariaDbTrainers.cs) |
| **TrainerSpecialities** | [TrainerSpeciality](Common/DB/Entity/TrainerSpeciality.cs) | [ITrainerSpeciality](Common/DB/IDBUnits/ITrainerSpeciality.cs) | [SqliteTrainerSpecialities](Drivers/SQLite/Tables/SqliteTrainerSpecialities.cs) | [MariaDbTrainerSpecialities](Drivers/MariaDB/Tables/MariaDbTrainerSpecialities.cs) |
| **ClassTypes** | [ClassType](Common/DB/Entity/ClassType.cs) | [IClassType](Common/DB/IDBUnits/IClassType.cs) | [SqliteClassTypes](Drivers/SQLite/Tables/SqliteClassTypes.cs) | [MariaDbClassTypes](Drivers/MariaDB/Tables/MariaDbClassTypes.cs) |
| **Rooms** | [Room](Common/DB/Entity/Room.cs) | [IRoom](Common/DB/IDBUnits/IRoom.cs) | [SqliteRooms](Drivers/SQLite/Tables/SqliteRooms.cs) | [MariaDbRooms](Drivers/MariaDB/Tables/MariaDbRooms.cs) |
| **RoomClassCompatibility** | [RoomClassCompatibility](Common/DB/Entity/RoomClassCompatibility.cs) | [IRoomClassCompatibility](Common/DB/IDBUnits/IRoomClassCompatibility.cs) | [SqliteRoomClassCompatibility](Drivers/SQLite/Tables/SqliteRoomClassCompatibility.cs) | [MariaDbRoomClassCompatibility](Drivers/MariaDB/Tables/MariaDbRoomClassCompatibility.cs) |
| **Schedule** | [Sсhedule](Common/DB/Entity/Sсhedule.cs) | [ISсhedule](Common/DB/IDBUnits/ISсhedule.cs) | [SqliteSchedule](Drivers/SQLite/Tables/SqliteSchedule.cs) | [MariaDbSchedule](Drivers/MariaDB/Tables/MariaDbSchedule.cs) |

---

## 5. Статус реализации по ТЗ

1. [x] **Слой `Common` (п. 5 ТЗ)**: модели сущностей с валидацией и универсальные интерфейсы `IDatabase` и `IDBUnits` без зависимостей от СУБД.
2. [x] **Драйвер `Drivers/SQLite` (п. 6, 8, 9 ТЗ)**: реализация всех 9 таблиц через [DAO.cs](Drivers/SQLite/DAO.cs), общий `Mutex`, `BEGIN EXCLUSIVE`, автосоздание каталога и таблиц в `Initialize()`.
3. [x] **Драйвер `Drivers/MariaDB` (п. 6, 8 ТЗ)**: реализация всех 9 таблиц через [DAO.cs](Drivers/MariaDB/DAO.cs) с клонированием `MySqlConnection`, автосозданием БД и таблиц в `Initialize()`.
4. [ ] **Архитектура подключения драйверов (п. 4, 6, 7 ТЗ)**:
   - В [API.csproj](API/API.csproj) используются статические `<ProjectReference>` на `SQLite.csproj` и `MariaDB.csproj` (по выбору пользователя вместо динамической загрузки через `Assembly`).
   - Выбор провайдера и строки подключения выполняется в `API/Program.cs` через [appsettings.json](API/appsettings.json) с регистрацией в DI интерфейса `IDatabase`.
5. [ ] **Слой Web API — эндпоинты и авторизация (п. 10, 11 ТЗ)**:
   - Реализация CRUD-эндпоинтов (`GET`, `GET(ID)`, `POST`, `PUT`, `DELETE`) для всех 9 таблиц.
   - Закрытие доступа к таблицам авторизацией.
