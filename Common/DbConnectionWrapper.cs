using System.Data;
using System.Data.Common;

namespace MyAPP.Common;

// Потокобезопасная generic-обёртка над подключением к базе данных (DbConnection)
// Реализует паттерн «одно постоянное соединение»:
// - Держит ровно одно постоянное соединение на протяжении всего жизненного цикла
// - Выстраивает параллельные обращения в очередь с помощью lock (_lock)
// - Автоматически проверяет и открывает соединение (EnsureOpen) перед выполнением команды
// - Принимает инструкции в виде функций высшего порядка (делегатов Func/Action)
// - Аккуратно закрывает соединение только при вызове Dispose()
public class DbConnectionWrapper<TConnection> : IDisposable where TConnection : DbConnection
{
    private readonly TConnection _connection;
    private readonly object _lock = new();
    private bool _disposed;

    // Инициализирует обёртку переданным экземпляром подключения
    public DbConnectionWrapper(TConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    }

    // Проверяет состояние соединения и открывает его, если оно закрыто
    private void EnsureOpen()
    {
        if (_connection.State != ConnectionState.Open)
        {
            _connection.Open();
        }
    }

    // Функция высшего порядка для выполнения операций с возвратом результата (TResult)
    // Синхронизирует доступ через lock, гарантирует открытое состояние соединения
    // и возвращает результат выполнения переданного делегата
    public TResult Execute<TResult>(Func<TConnection, TResult> action)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(action);

        lock (_lock)
        {
            EnsureOpen();
            return action(_connection);
        }
    }

    // Функция высшего порядка для выполнения операций без возврата результата (void)
    // Синхронизирует доступ через lock и гарантирует открытое состояние соединения
    public void Execute(Action<TConnection> action)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(action);

        lock (_lock)
        {
            EnsureOpen();
            action(_connection);
        }
    }

    // Закрывает и освобождает соединение ровно один раз в конце жизненного цикла
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _connection.Dispose();
        }

        GC.SuppressFinalize(this);
    }
}
