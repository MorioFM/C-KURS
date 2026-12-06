using System.Data;
using Microsoft.Data.Sqlite;

namespace MyAPP.Drivers.SQLite;

// Синглтон доступа к данным SQLite:
// - Синхронизирует все запросы через общий Mutex (требование п. 9 ТЗ)
// - Включает контроль внешних ключей (PRAGMA foreign_keys = ON) и ожидание блокировки (busy_timeout)
// - Использует BEGIN EXCLUSIVE для операций записи, чтобы избежать конфликтов блокировки файла БД
public sealed class DAO
{
    private static readonly object SyncRoot = new();
    private static DAO? _instance;

    private readonly string _connectionString;
    private readonly Mutex _mutex = new(false);
    private int _released;

    private DAO(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Строка подключения SQLite не может быть пустой.", nameof(connectionString));
        }

        // Если в пути указана папка, которой ещё нет, создаём её до первого открытия БД
        EnsureDirectoryExists(connectionString);
        _connectionString = connectionString;
    }

    // Инициализирует DAO для SQLite по строке подключения; при повторном вызове освобождает старый экземпляр
    public static void Initialize(string connectionString)
    {
        DAO? previous;
        lock (SyncRoot)
        {
            previous = _instance;
            _instance = new DAO(connectionString);
        }

        previous?.Release();
    }

    // Точка доступа к DAO из всех классов таблиц (SqliteClients, SqliteSchedule и др.)
    public static DAO Instance =>
        Volatile.Read(ref _instance)
        ?? throw new InvalidOperationException("DAO.Initialize(connectionString) должен быть вызван первым.");

    // Проверяет доступность файла БД под защитой Mutex (возвращает true/false без выброса исключения)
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
        Func<SqliteDataReader, T> mapper,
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
        Func<SqliteDataReader, T> mapper,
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

    // Выполняет запрос, возвращающий одно значение (например, COUNT(1) для подсчёта записей)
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

    // Выполняет INSERT, UPDATE или DELETE под эксклюзивной блокировкой таблиц; возвращает число затронутых строк
    public int ExecuteNonQuery(string sql, params (string Name, object? Value)[] parameters)
    {
        return Execute(connection =>
        {
            using var command = CreateCommand(connection, sql, parameters);
            return command.ExecuteNonQuery();
        }, exclusive: true);
    }

    // Выполняет пакет DDL-скриптов (создание всех таблиц) в одной эксклюзивной транзакции
    public void ExecuteBatch(IEnumerable<string> scripts)
    {
        ArgumentNullException.ThrowIfNull(scripts);

        Execute(connection =>
        {
            foreach (var sql in scripts)
            {
                ExecuteRaw(connection, sql);
            }

            return true;
        }, exclusive: true);
    }

    // Дожидается завершения текущей операции под Mutex и безопасно освобождает его при остановке приложения
    public void Release()
    {
        if (Interlocked.Exchange(ref _released, 1) != 0)
        {
            return;
        }

        _mutex.WaitOne();
        try { }
        finally
        {
            _mutex.ReleaseMutex();
        }
        _mutex.Dispose();

        lock (SyncRoot)
        {
            if (ReferenceEquals(_instance, this))
            {
                _instance = null;
            }
        }
    }

    // Единая точка выполнения любого SQL-запроса:
    // 1) захватывает Mutex -> 2) открывает новое соединение -> 3) включает PRAGMA -> 4) при записи открывает BEGIN EXCLUSIVE
    private TResult Execute<TResult>(Func<SqliteConnection, TResult> action, bool exclusive = false)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _released) != 0, this);

        _mutex.WaitOne();
        try
        {
            if (Volatile.Read(ref _released) != 0)
            {
                throw new ObjectDisposedException(nameof(DAO));
            }

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            // В SQLite внешние ключи выключены по умолчанию для каждого нового соединения — включаем явно
            ExecuteRaw(connection, "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;");

            if (!exclusive)
            {
                return action(connection);
            }

            ExecuteRaw(connection, "BEGIN EXCLUSIVE;");
            try
            {
                var result = action(connection);
                ExecuteRaw(connection, "COMMIT;");
                return result;
            }
            catch
            {
                try { ExecuteRaw(connection, "ROLLBACK;"); } catch { }
                throw;
            }
        }
        finally
        {
            _mutex.ReleaseMutex();
        }
    }

    private static void EnsureDirectoryExists(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.DataSource) ||
            builder.DataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(builder.DataSource));
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    private static void ExecuteRaw(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    // Создаёт параметризованную команду (защита от SQL-инъекций; null преобразуется в DBNull.Value)
    private static SqliteCommand CreateCommand(
        SqliteConnection connection,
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
