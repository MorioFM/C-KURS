using System.Data;
using Microsoft.Data.Sqlite;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;
using MyAPP.Drivers.SQLite.Tables;

namespace MyAPP.Drivers.SQLite;

// Главный класс драйвера SQLite: управляет общим Mutex, инициализацией БД и таблицами
public class SqliteDatabase : IDatabase
{
    private readonly string _connectionString;
    private readonly Mutex _mutex = new(false);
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

    // Инициализирует драйвер SQLite по строке подключения и создаёт все репозитории таблиц
    public SqliteDatabase(string connectionString = "Data Source=fitness.db")
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Строка подключения SQLite не может быть пустой.", nameof(connectionString));
        }

        EnsureDirectoryExists(connectionString);
        _connectionString = connectionString;

        ClassTypes = new SqliteClassTypes(CreateExecutor<ClassType>());
        Clients = new SqliteClients(CreateExecutor<Client>());
        GroupMembers = new SqliteGroupMembers(CreateExecutor<GroupMembers>());
        Rooms = new SqliteRooms(CreateExecutor<Room>());
        RoomClassCompatibilities = new SqliteRoomClassCompatibility(CreateExecutor<RoomClassCompatibility>());
        StudyGroups = new SqliteStudyGroups(CreateExecutor<StudyGroup>());
        Schedules = new SqliteSchedule(CreateExecutor<Sсhedule>());
        Trainers = new SqliteTrainers(CreateExecutor<Trainer>());
        TrainerSpecialities = new SqliteTrainerSpecialities(CreateExecutor<TrainerSpeciality>());
    }

    // Создаёт экземпляр исполнителя SqliteExecutor<T> с общим Mutex и отслеживанием активных операций
    public SqliteExecutor<T> CreateExecutor<T>()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _released) != 0, this);
        return new SqliteExecutor<T>(_connectionString, _mutex, BeginOperation, EndOperation);
    }

    // Проверяет и создаёт родительскую директорию для файла БД SQLite
    private static void EnsureDirectoryExists(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.DataSource) ||
            builder.DataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var fullPath = Path.GetFullPath(builder.DataSource);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    // Проверяет доступность подключения к базе данных SQLite под защитой общего Mutex
    public bool TestConnection()
    {
        BeginOperation();
        try
        {
            _mutex.WaitOne();
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                connection.Open();
                return connection.State == ConnectionState.Open;
            }
            catch
            {
                return false;
            }
            finally
            {
                _mutex.ReleaseMutex();
            }
        }
        finally
        {
            EndOperation();
        }
    }

    // Инициализирует все таблицы SQLite через массив SQL-скриптов под защитой Mutex и эксклюзивной блокировки
    public void Initialize()
    {
        // Порядок создания учитывает зависимости внешних ключей
        string[] createScripts =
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
        ];

        CreateExecutor<object>().ExecuteWithTableLock(connection =>
        {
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
            throw new ObjectDisposedException(nameof(SqliteDatabase));
        }
    }

    // Регистрирует завершение операции
    internal void EndOperation()
    {
        Interlocked.Decrement(ref _activeOperations);
    }

    // Ожидает завершения активных операций и безопасно освобождает общий Mutex
    public void Release()
    {
        if (Interlocked.Exchange(ref _released, 1) != 0)
        {
            return;
        }

        SpinWait.SpinUntil(() => Volatile.Read(ref _activeOperations) == 0);
        _mutex.Dispose();
    }

    // Освобождает ресурсы драйвера SQLite
    public void Dispose()
    {
        Release();
        GC.SuppressFinalize(this);
    }
}

