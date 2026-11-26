using System.Data;
using Microsoft.Data.Sqlite;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;

using MyAPP.Drivers.SQLite;

namespace MyAPP.Drivers.SQLite.Tables;

// Таблица Clients в SQLite: описывает SQL-операции и передаёт их в SqliteExecutor
public class SqliteClients : IClient
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS Clients (
            ClientID INTEGER PRIMARY KEY AUTOINCREMENT,
            FullName TEXT NOT NULL,
            PhoneNumber TEXT,
            Adress TEXT NOT NULL
        );

        CREATE INDEX IF NOT EXISTS idx_clients_phone ON Clients (PhoneNumber);
        CREATE INDEX IF NOT EXISTS idx_clients_fullname ON Clients (FullName);
        """;

    private readonly SqliteExecutor<Client> _executor;

    public int ClientID { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Adress { get; set; } = string.Empty;

    // Создаёт обработчик таблицы Clients с исполнителем SqliteExecutor<Client>
    public SqliteClients(SqliteExecutor<Client> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Преобразует текущую строку SqliteDataReader в объект Client
    private static Client Map(SqliteDataReader reader)
    {
        return new Client
        {
            ClientID = reader.GetInt32("ClientID"),
            FullName = reader.GetString("FullName"),
            PhoneNumber = reader.IsDBNull("PhoneNumber") ? null : reader.GetString("PhoneNumber"),
            Adress = reader.GetString("Adress")
        };
    }

    // Возвращает список всех клиентов
    public List<Client> Get()
    {
        const string sql = "SELECT ClientID, FullName, PhoneNumber, Adress FROM Clients;";
        return _executor.ExecuteReader(sql, Map);
    }

    // Возвращает клиента по идентификатору или null, если запись не найдена
    public Client? Get(int id)
    {
        const string sql = "SELECT ClientID, FullName, PhoneNumber, Adress FROM Clients WHERE ClientID = @Id;";
        return _executor.ReadSingle(sql, Map, ("@Id", id));
    }

    // Добавляет нового клиента в таблицу Clients
    public void Post(Client item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            INSERT INTO Clients (FullName, PhoneNumber, Adress)
            VALUES (@FullName, @PhoneNumber, @Adress);
            """;
        _executor.ExecuteNonQuery(
            sql,
            ("@FullName", item.FullName),
            ("@PhoneNumber", item.PhoneNumber),
            ("@Adress", item.Adress));
    }

    // Обновляет данные существующего клиента по идентификатору
    public void Put(int id, Client item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            UPDATE Clients
            SET FullName = @FullName,
                PhoneNumber = @PhoneNumber,
                Adress = @Adress
            WHERE ClientID = @Id;
            """;
        _executor.ExecuteNonQuery(
            sql,
            ("@Id", id),
            ("@FullName", item.FullName),
            ("@PhoneNumber", item.PhoneNumber),
            ("@Adress", item.Adress));
    }

    // Удаляет клиента по идентификатору
    public void Delete(int id)
    {
        const string sql = "DELETE FROM Clients WHERE ClientID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id));
    }

    // Ищет клиента по точному номеру телефона
    public Client? GetByPhoneNumber(string phoneNumber)
    {
        const string sql = "SELECT ClientID, FullName, PhoneNumber, Adress FROM Clients WHERE PhoneNumber = @PhoneNumber;";
        return _executor.ReadSingle(sql, Map, ("@PhoneNumber", phoneNumber));
    }

    // Ищет клиентов по частичному совпадению ФИО
    public List<Client> SearchByFullName(string fullName)
    {
        const string sql = "SELECT ClientID, FullName, PhoneNumber, Adress FROM Clients WHERE FullName LIKE @Pattern;";
        return _executor.ExecuteReader(sql, Map, ("@Pattern", $"%{fullName}%"));
    }

    // Возвращает всех клиентов, состоящих в указанной учебной группе
    public List<Client> GetByGroupId(int groupId)
    {
        const string sql = """
            SELECT c.ClientID, c.FullName, c.PhoneNumber, c.Adress
            FROM Clients c
            INNER JOIN GroupMembers gm ON c.ClientID = gm.ClientID
            WHERE gm.GroupID = @GroupID;
            """;
        return _executor.ExecuteReader(sql, Map, ("@GroupID", groupId));
    }

    // Проверяет существование клиента по его идентификатору
    public bool Exists(int clientId)
    {
        const string sql = "SELECT COUNT(1) FROM Clients WHERE ClientID = @ClientID;";
        return _executor.Exists(sql, ("@ClientID", clientId));
    }
}

