using MyAPP.Common.DB.IDBUnits;
using MyAPP.Drivers.SQLite.Tables;

namespace MyAPP.Drivers.SQLite;

// Главный класс драйвера SQLite (реализует IDatabase из Common):
// инициализирует DAO (общий Mutex) и предоставляет доступ ко всем 9 таблицам через общие интерфейсы
public class SqliteDatabase : IDatabase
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

    // Инициализирует DAO по строке подключения (из appsettings.json) и создаёт обработчики таблиц
    public SqliteDatabase(string connectionString = "Data Source=fitness.db")
    {
        DAO.Initialize(connectionString);

        ClassTypes = new SqliteClassTypes();
        Clients = new SqliteClients();
        GroupMembers = new SqliteGroupMembers();
        Rooms = new SqliteRooms();
        RoomClassCompatibilities = new SqliteRoomClassCompatibility();
        StudyGroups = new SqliteStudyGroups();
        Schedules = new SqliteSchedule();
        Trainers = new SqliteTrainers();
        TrainerSpecialities = new SqliteTrainerSpecialities();
    }

    public bool TestConnection() => DAO.Instance.TestConnection();

    // Создаёт все таблицы строго в порядке зависимостей внешних ключей:
    // сначала базовые таблицы, затем таблицы-связки M:N, в конце — Schedule
    public void Initialize() => DAO.Instance.ExecuteBatch(
    [
        SqliteClients.CreateSql,
        SqliteStudyGroups.CreateSql,
        SqliteTrainers.CreateSql,
        SqliteClassTypes.CreateSql,
        SqliteRooms.CreateSql,
        SqliteGroupMembers.CreateSql,
        SqliteTrainerSpecialities.CreateSql,
        SqliteRoomClassCompatibility.CreateSql,
        SqliteSchedule.CreateSql
    ]);

    // Вызывается при остановке приложения из Program.cs для освобождения общего Mutex в DAO
    public void Release() => DAO.Instance.Release();

    public void Dispose()
    {
        Release();
        GC.SuppressFinalize(this);
    }
}
