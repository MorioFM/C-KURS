using System.Data;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;
using MyAPP.Drivers.MariaDB.Tables;
using MySqlConnector;

namespace MyAPP.Drivers.MariaDB;

// Главный класс драйвера MariaDB: управляет прототипом подключения для клонирования, инициализацией БД и таблицами
public class MariaDbDatabase : IDatabase
{
    private readonly MySqlConnection _prototypeConnection;
    private readonly string _connectionString;
    private int _released;
    private int _activeOperations;

    public IClassType ClassTypes { get; }
    public IClient Clients { get; }
    public IGroupMembers GroupMembers { get; }
    public IRoom Rooms { get; }
    public IRoomClassCompatibility RoomClassCompatibilities { get; }
    public IStudyGroup StudyGroups { get; }
    public ISсhedule Schedules { get; }
    public ITrainer Trainers { get; }
    public ITrainerSpeciality TrainerSpecialities { get; }

    // Инициализирует драйвер MariaDB по строке подключения и создаёт все репозитории таблиц
    public MariaDbDatabase(string connectionString = "Server=localhost;Database=fitness;User ID=root;Password=;")
        : this(new MySqlConnection(connectionString))
    {
    }

    // Инициализирует драйвер MariaDB поверх прототипа MySqlConnection, который клонируется для каждой операции
    public MariaDbDatabase(MySqlConnection prototypeConnection)
    {
        _prototypeConnection = prototypeConnection ?? throw new ArgumentNullException(nameof(prototypeConnection));
        _connectionString = _prototypeConnection.ConnectionString;

        ClassTypes = new MariaDbClassTypes(CreateExecutor<ClassType>());
        Clients = new MariaDbClients(CreateExecutor<Client>());
        GroupMembers = new MariaDbGroupMembers(CreateExecutor<GroupMembers>());
        Rooms = new MariaDbRooms(CreateExecutor<Room>());
        RoomClassCompatibilities = new MariaDbRoomClassCompatibility(CreateExecutor<RoomClassCompatibility>());
        StudyGroups = new MariaDbStudyGroups(CreateExecutor<StudyGroup>());
        Schedules = new MariaDbSchedule(CreateExecutor<Sсhedule>());
        Trainers = new MariaDbTrainers(CreateExecutor<Trainer>());
        TrainerSpecialities = new MariaDbTrainerSpecialities(CreateExecutor<TrainerSpeciality>());
    }

    // Создаёт экземпляр исполнителя MariaDbExecutor<T> на базе прототипа подключения
    public MariaDbExecutor<T> CreateExecutor<T>()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _released) != 0, this);
        return new MariaDbExecutor<T>(_prototypeConnection, BeginOperation, EndOperation);
    }

    // Гарантирует существование целевой базы данных на сервере MariaDB перед созданием таблиц
    private static void EnsureDatabaseExists(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        var builder = new MySqlConnectionStringBuilder(connectionString);
        var databaseName = builder.Database;
        if (string.IsNullOrWhiteSpace(databaseName))
        {
            return;
        }

        builder.Database = string.Empty;
        using var connection = new MySqlConnection(builder.ConnectionString);
        connection.Open();

        var escapedDatabase = databaseName.Replace("`", "``");
        using var command = connection.CreateCommand();
        command.CommandText =
            $"CREATE DATABASE IF NOT EXISTS `{escapedDatabase}` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;";
        command.ExecuteNonQuery();
    }

    // Проверяет доступность подключения к серверу MariaDB через клонирование эталонного соединения
    public bool TestConnection()
    {
        BeginOperation();
        try
        {
            using var connection = _prototypeConnection.Clone();
            connection.Open();
            return connection.State == ConnectionState.Open;
        }
        catch
        {
            return false;
        }
        finally
        {
            EndOperation();
        }
    }

    // Создаёт базу данных (если её нет) и инициализирует все таблицы через массив SQL-скриптов на клонированном подключении
    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _released) != 0, this);
        EnsureDatabaseExists(_connectionString);

        // Порядок создания учитывает зависимости внешних ключей
        string[] createScripts =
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
        ];

        CreateExecutor<object>().Execute(connection =>
        {
            using (var fkOn = connection.CreateCommand())
            {
                fkOn.CommandText = "SET FOREIGN_KEY_CHECKS = 1;";
                fkOn.ExecuteNonQuery();
            }

            foreach (var sql in createScripts)
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                command.ExecuteNonQuery();
            }

            return true;
        });
    }

    // Регистрирует начало операции и запрещает запуск новых операций после вызова Release()
    internal void BeginOperation()
    {
        Interlocked.Increment(ref _activeOperations);
        if (Volatile.Read(ref _released) != 0)
        {
            Interlocked.Decrement(ref _activeOperations);
            throw new ObjectDisposedException(nameof(MariaDbDatabase));
        }
    }

    // Регистрирует завершение операции
    internal void EndOperation()
    {
        Interlocked.Decrement(ref _activeOperations);
    }

    // Ожидает завершения активных операций и освобождает эталонное подключение MariaDB
    public void Release()
    {
        if (Interlocked.Exchange(ref _released, 1) != 0)
        {
            return;
        }

        SpinWait.SpinUntil(() => Volatile.Read(ref _activeOperations) == 0);
        _prototypeConnection.Dispose();
    }

    // Освобождает ресурсы драйвера MariaDB
    public void Dispose()
    {
        Release();
        GC.SuppressFinalize(this);
    }
}

