using MySqlConnector;

namespace MyAPP.Drivers.MariaDB;

// Универсальный generic-исполнитель операций MariaDB:
// клонирует эталонное подключение, открывает его, выполняет операцию и закрывает клон (без Mutex)
public class MariaDbExecutor<T>
{
    private readonly MySqlConnection _prototypeConnection;
    private readonly Action? _beginOperation;
    private readonly Action? _endOperation;

    // Создаёт исполнитель операций MariaDB на основе прототипа подключения для клонирования
    public MariaDbExecutor(MySqlConnection prototypeConnection)
        : this(prototypeConnection, null, null)
    {
    }

    // Создаёт исполнитель операций MariaDB с отслеживанием активных операций контекста БД
    internal MariaDbExecutor(
        MySqlConnection prototypeConnection,
        Action? beginOperation,
        Action? endOperation)
    {
        _prototypeConnection = prototypeConnection ?? throw new ArgumentNullException(nameof(prototypeConnection));
        _beginOperation = beginOperation;
        _endOperation = endOperation;
    }

    // Клонирует подключение, открывает его, выполняет операцию с возвратом результата и закрывает клон
    public TResult Execute<TResult>(Func<MySqlConnection, TResult> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        _beginOperation?.Invoke();
        try
        {
            using var connection = OpenClonedConnection();
            return operation(connection);
        }
        finally
        {
            _endOperation?.Invoke();
        }
    }

    // Клонирует эталонное подключение и открывает его для текущей операции
    private MySqlConnection OpenClonedConnection()
    {
        var connection = _prototypeConnection.Clone();
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    // Клонирует подключение, открывает его и выполняет операцию без возврата результата
    public void Execute(Action<MySqlConnection> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        Execute(connection =>
        {
            operation(connection);
            return true;
        });
    }

    // Создаёт команду MariaDB с переданными SQL-текстом и параметрами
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

    // Выполняет SELECT-запрос и возвращает список объектов типа T
    public List<T> ExecuteReader(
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

    // Выполняет SELECT-запрос и возвращает первую найденную запись типа T либо default
    public T? ReadSingle(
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

    // Выполняет команду изменения данных (INSERT, UPDATE, DELETE) без возврата выборки
    public int ExecuteNonQuery(string sql, params (string Name, object? Value)[] parameters)
    {
        return Execute(connection =>
        {
            using var command = CreateCommand(connection, sql, parameters);
            return command.ExecuteNonQuery();
        });
    }
}

