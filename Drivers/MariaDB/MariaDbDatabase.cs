using MyAPP.Common.DB.IDBUnits;
using MyAPP.Drivers.MariaDB.Tables;
using MySqlConnector;

namespace MyAPP.Drivers.MariaDB;

// Главный класс драйвера MariaDB (реализует IDatabase из Common):
// инициализирует DAO и предоставляет доступ ко всем 9 таблицам через общие интерфейсы
public class MariaDbDatabase : IDatabase
{
    public IClassType ClassTypes { get; }
    public IClient Clients { get; }
    public IGroupMembers GroupMembers { get; }
    public IRoom Rooms { get; }
    public IRoomClassCompatibility RoomClassCompatibilities { get; }
    public IStudyGroup StudyGroups { get; }
    public ISсhedule Schedules { get; }
    public ITrainer Trainers { get; }
    public ITrainerSpeciality TrainerSpecialities { get; }

    // Создаёт драйвер по строке подключения (берётся из appsettings.json)
    public MariaDbDatabase(string connectionString = "Server=localhost;Database=fitness;User ID=root;Password=;")
        : this(new MySqlConnection(connectionString))
    {
    }

    // Инициализирует DAO и создаёт обработчики таблиц (внутри они обращаются к DAO.Instance)
    public MariaDbDatabase(MySqlConnection prototypeConnection)
    {
        DAO.Initialize(prototypeConnection);

        ClassTypes = new MariaDbClassTypes();
        Clients = new MariaDbClients();
        GroupMembers = new MariaDbGroupMembers();
        Rooms = new MariaDbRooms();
        RoomClassCompatibilities = new MariaDbRoomClassCompatibility();
        StudyGroups = new MariaDbStudyGroups();
        Schedules = new MariaDbSchedule();
        Trainers = new MariaDbTrainers();
        TrainerSpecialities = new MariaDbTrainerSpecialities();
    }

    public bool TestConnection() => DAO.Instance.TestConnection();

    // Создаёт БД (если её нет) и таблицы строго в порядке зависимостей внешних ключей:
    // сначала базовые таблицы, затем таблицы-связки M:N, в конце — Schedule
    public void Initialize() => DAO.Instance.EnsureDatabaseAndTables(
    [
        MariaDbClients.CreateSql,
        MariaDbStudyGroups.CreateSql,
        MariaDbTrainers.CreateSql,
        MariaDbClassTypes.CreateSql,
        MariaDbRooms.CreateSql,
        MariaDbGroupMembers.CreateSql,
        MariaDbTrainerSpecialities.CreateSql,
        MariaDbRoomClassCompatibility.CreateSql,
        MariaDbSchedule.CreateSql
    ]);

    // Вызывается при остановке приложения из Program.cs для освобождения ресурсов DAO
    public void Release() => DAO.Instance.Release();

    public void Dispose()
    {
        Release();
        GC.SuppressFinalize(this);
    }
}
