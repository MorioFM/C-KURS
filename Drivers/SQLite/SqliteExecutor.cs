using Microsoft.Data.Sqlite;

namespace MyAPP.Drivers.SQLite;

// Универсальный generic-исполнитель операций SQLite:
// - Синхронизирует все запросы через общий Mutex
// - Блокирует таблицы SQLite (BEGIN EXCLUSIVE) при изменении данных
public class SqliteExecutor<T>
{
    private readonly string _connectionString;
    private readonly Mutex _mutex;
    private readonly Action? _beginOperation;
    private readonly Action? _endOperation;

    // Создаёт исполнитель SQLite-операций с общим мьютексом синхронизации
    public SqliteExecutor(string connectionString, Mutex mutex)
        : this(connectionString, mutex, null, null)
    {
    }

    // Создаёт исполнитель SQLite-операций с мьютексом и отслеживанием активных операций контекста БД
    internal SqliteExecutor(
        string connectionString,
        Mutex mutex,
        Action? beginOperation,
        Action? endOperation)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Строка подключения SQLite не может быть пустой.", nameof(connectionString));
        }

        _connectionString = connectionString;
        _mutex = mutex ?? throw new ArgumentNullException(nameof(mutex));
        _beginOperation = beginOperation;
        _endOperation = endOperation;
    }

    // Выполняет операцию с возвратом результата под защитой Mutex и с новым открытым подключением
    public TResult Execute<TResult>(Func<SqliteConnection, TResult> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        _beginOperation?.Invoke();
        try
        {
            _mutex.WaitOne();
            try
            {
                using var connection = OpenConnection();
                return operation(connection);
            }
            finally
            {
                _mutex.ReleaseMutex();
            }
        }
        finally
        {
            _endOperation?.Invoke();
        }
    }

    // Выполняет операцию без возврата результата под защитой Mutex
    public void Execute(Action<SqliteConnection> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        Execute(connection =>
        {
            operation(connection);
            return true;
        });
    }

    // Выполняет операцию изменения данных с эксклюзивной блокировкой таблиц SQLite (BEGIN EXCLUSIVE)
    public TResult ExecuteWithTableLock<TResult>(Func<SqliteConnection, TResult> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        return Execute(connection =>
        {
            ExecuteControlCommand(connection, "BEGIN EXCLUSIVE;");
            try
            {
                var result = operation(connection);
                ExecuteControlCommand(connection, "COMMIT;");
                return result;
            }
            catch
            {
                try { ExecuteControlCommand(connection, "ROLLBACK;"); } catch { }
                throw;
            }
        });
    }

    // Выполняет операцию изменения данных без возврата результата с блокировкой таблиц SQLite
    public void ExecuteWithTableLock(Action<SqliteConnection> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        ExecuteWithTableLock(connection =>
        {
            operation(connection);
            return true;
        });
    }

    // Открывает подключение SQLite, включает контроль внешних ключей и таймаут ожидания блокировки
    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            connection.Open();
            ExecuteControlCommand(connection, "PRAGMA foreign_keys = ON;");
            ExecuteControlCommand(connection, "PRAGMA busy_timeout = 5000;");
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    // Выполняет служебную SQL-команду (PRAGMA или управление транзакцией блокировки)
    private static void ExecuteControlCommand(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    // Создаёт команду SQLite с переданными SQL-текстом и параметрами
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

    // Выполняет SELECT-запрос и возвращает список объектов типа T
    public List<T> ExecuteReader(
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

    // Выполняет SELECT-запрос и возвращает первую найденную запись типа T либо default
    public T? ReadSingle(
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

    // Выполняет скалярный запрос (например, COUNT) и приводит результат к TScalar
    public TScalar? ExecuteScalar<TScalar>(string sql, params (string Name, object? Value)[] parameters)
    {
        return Execute(connection =>
        {
            using var command = CreateCommand(connection, sql, parameters);
            var value = command.ExecuteScalar();

            if (value is null || value == DBNull.Value)
            {
                return default;
            }

            return (TScalar)Convert.ChangeType(value, typeof(TScalar));
        });
    }

    // Проверяет наличие записей по SQL-запросу, возвращающему количество строк
    public bool Exists(string sql, params (string Name, object? Value)[] parameters)
    {
        return ExecuteScalar<long>(sql, parameters) > 0;
    }

    // Выполняет команду изменения данных (INSERT, UPDATE, DELETE) с блокировкой таблиц SQLite
    public int ExecuteNonQuery(string sql, params (string Name, object? Value)[] parameters)
    {
        return ExecuteWithTableLock(connection =>
        {
            using var command = CreateCommand(connection, sql, parameters);
            return command.ExecuteNonQuery();
        });
    }
}

