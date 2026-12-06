using System.Data;
using MySqlConnector;

namespace MyAPP.Drivers.MariaDB;

// Синглтон доступа к данным MariaDB:
// - Инициализируется один раз при создании MariaDbDatabase
// - Клонирует эталонное подключение для каждой операции (потокобезопасно через пул MySqlConnector, без Mutex)
public sealed class DAO
{
    private static readonly object SyncRoot = new();
    private static DAO? _instance;

    // Эталонное подключение — само не открывается для запросов, а клонируется через Clone()
    private readonly MySqlConnection _prototypeConnection;
    private int _released;

    private DAO(MySqlConnection prototypeConnection)
    {
        _prototypeConnection = prototypeConnection ?? throw new ArgumentNullException(nameof(prototypeConnection));
    }

    // Инициализирует DAO по строке подключения (создаёт эталонный MySqlConnection)
    public static void Initialize(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Строка подключения MariaDB не может быть пустой.", nameof(connectionString));
        }

        Initialize(new MySqlConnection(connectionString));
    }

    // Инициализирует DAO на базе готового подключения; при повторном вызове освобождает старый экземпляр
    public static void Initialize(MySqlConnection prototypeConnection)
    {
        ArgumentNullException.ThrowIfNull(prototypeConnection);

        DAO? previous;
        lock (SyncRoot)
        {
            previous = _instance;
            _instance = new DAO(prototypeConnection);
        }

        previous?.Release();
    }

    // Точка доступа к DAO из всех классов таблиц (MariaDbClients, MariaDbSchedule и др.)
    public static DAO Instance =>
        Volatile.Read(ref _instance)
        ?? throw new InvalidOperationException("DAO.Initialize(connectionString) должен быть вызван первым.");

    // Сначала создаёт саму базу данных на сервере (если её нет), затем выполняет DDL-скрипты создания таблиц
    public void EnsureDatabaseAndTables(IEnumerable<string> scripts)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _released) != 0, this);

        EnsureDatabaseExists();

        Execute(connection =>
        {
            // Гарантируем проверку внешних ключей перед созданием/использованием таблиц
            ExecuteRaw(connection, "SET FOREIGN_KEY_CHECKS = 1;");
            foreach (var sql in scripts)
            {
                ExecuteRaw(connection, sql);
            }

            return true;
        });
    }

    // Проверяет, доступен ли сервер MariaDB и указанная БД (возвращает true/false без выброса исключения)
    public bool TestConnection()
    {
        try
        {
            return Execute(connection => connection.State == ConnectionState.Open);
        }
        catch
        {
            return false;
        }
    }

    // Выполняет SELECT и преобразует каждую строку в объект T через функцию mapper
    public List<T> ExecuteReader<T>(
        string sql,
        Func<MySqlDataReader, T> mapper,
        params (string Name, object? Value)[] parameters)
    {
        ArgumentNullException.ThrowIfNull(mapper);

        return Execute(connection =>
        {
            var result = new List<T>();
            using var command = CreateCommand(connection, sql, parameters);
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                result.Add(mapper(reader));
            }

            return result;
        });
    }

    // Выполняет SELECT и возвращает первую найденную запись или null/default, если ничего не найдено
    public T? ReadSingle<T>(
        string sql,
        Func<MySqlDataReader, T> mapper,
        params (string Name, object? Value)[] parameters)
    {
        ArgumentNullException.ThrowIfNull(mapper);

        return Execute(connection =>
        {
            using var command = CreateCommand(connection, sql, parameters);
            using var reader = command.ExecuteReader();
            return reader.Read() ? mapper(reader) : default;
        });
    }

    // Выполняет запрос, возвращающий одно значение (например, COUNT(1) или MAX(id))
    public TScalar? ExecuteScalar<TScalar>(string sql, params (string Name, object? Value)[] parameters)
    {
        return Execute(connection =>
        {
            using var command = CreateCommand(connection, sql, parameters);
            var value = command.ExecuteScalar();
            return value is null || value == DBNull.Value
                ? default
                : (TScalar)Convert.ChangeType(value, typeof(TScalar));
        });
    }

    // Удобная проверка наличия записи по запросу вида SELECT COUNT(1) FROM ...
    public bool Exists(string sql, params (string Name, object? Value)[] parameters) =>
        ExecuteScalar<long>(sql, parameters) > 0;

    // Выполняет INSERT, UPDATE или DELETE; возвращает количество затронутых строк
    public int ExecuteNonQuery(string sql, params (string Name, object? Value)[] parameters)
    {
        return Execute(connection =>
        {
            using var command = CreateCommand(connection, sql, parameters);
            return command.ExecuteNonQuery();
        });
    }

    // Освобождает эталонное подключение при завершении работы приложения
    public void Release()
    {
        if (Interlocked.Exchange(ref _released, 1) != 0)
        {
            return;
        }

        _prototypeConnection.Dispose();

        lock (SyncRoot)
        {
            if (ReferenceEquals(_instance, this))
            {
                _instance = null;
            }
        }
    }

    // Подключается к серверу без имени БД и создаёт базу, если она отсутствует (п. 8)
    private void EnsureDatabaseExists()
    {
        var connectionString = _prototypeConnection.ConnectionString;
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
        ExecuteRaw(
            connection,
            $"CREATE DATABASE IF NOT EXISTS `{escapedDatabase}` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;");
    }

    // Единая точка выполнения любого SQL: клонирует подключение, открывает его и гарантированно закрывает через using
    private TResult Execute<TResult>(Func<MySqlConnection, TResult> action)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _released) != 0, this);

        using var connection = _prototypeConnection.Clone();
        connection.Open();
        return action(connection);
    }

    private static void ExecuteRaw(MySqlConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    // Создаёт параметризованную команду (защита от SQL-инъекций; null преобразуется в DBNull.Value)
    private static MySqlCommand CreateCommand(
        MySqlConnection connection,
        string sql,
        (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
