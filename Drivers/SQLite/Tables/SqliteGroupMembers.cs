using System.Data;
using Microsoft.Data.Sqlite;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;

using MyAPP.Drivers.SQLite;

namespace MyAPP.Drivers.SQLite.Tables;

// Таблица GroupMembers в SQLite: описывает SQL-операции и передаёт их в SqliteExecutor
public class SqliteGroupMembers : IGroupMembers
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS GroupMembers (
            GroupMembersID INTEGER PRIMARY KEY AUTOINCREMENT,
            GroupID INTEGER NOT NULL,
            ClientID INTEGER NOT NULL,
            UNIQUE (GroupID, ClientID),
            FOREIGN KEY (GroupID) REFERENCES StudyGroups (GroupID) ON DELETE CASCADE ON UPDATE CASCADE,
            FOREIGN KEY (ClientID) REFERENCES Clients (ClientID) ON DELETE CASCADE ON UPDATE CASCADE
        );

        CREATE INDEX IF NOT EXISTS idx_groupmembers_client ON GroupMembers (ClientID);
        CREATE INDEX IF NOT EXISTS idx_groupmembers_group ON GroupMembers (GroupID);
        """;

    private readonly SqliteExecutor<GroupMembers> _executor;

    public int GroupMembersID { get; set; }
    public int GroupID { get; set; }
    public int ClientID { get; set; }

    // Создаёт обработчик таблицы GroupMembers с исполнителем SqliteExecutor<GroupMembers>
    public SqliteGroupMembers(SqliteExecutor<GroupMembers> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Преобразует текущую строку SqliteDataReader в объект GroupMembers
    private static GroupMembers Map(SqliteDataReader reader)
    {
        return new GroupMembers
        {
            GroupMembersID = reader.GetInt32("GroupMembersID"),
            GroupID = reader.GetInt32("GroupID"),
            ClientID = reader.GetInt32("ClientID")
        };
    }

    // Возвращает все записи о членстве клиентов в группах
    public List<GroupMembers> Get()
    {
        const string sql = "SELECT GroupMembersID, GroupID, ClientID FROM GroupMembers;";
        return _executor.ExecuteReader(sql, Map);
    }

    // Возвращает запись о членстве по идентификатору или null
    public GroupMembers? Get(int id)
    {
        const string sql = "SELECT GroupMembersID, GroupID, ClientID FROM GroupMembers WHERE GroupMembersID = @Id;";
        return _executor.ReadSingle(sql, Map, ("@Id", id));
    }

    // Добавляет запись о членстве клиента в группе
    public void Post(GroupMembers item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = "INSERT INTO GroupMembers (GroupID, ClientID) VALUES (@GroupID, @ClientID);";
        _executor.ExecuteNonQuery(sql, ("@GroupID", item.GroupID), ("@ClientID", item.ClientID));
    }

    // Обновляет запись о членстве клиента в группе
    public void Put(int id, GroupMembers item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            UPDATE GroupMembers
            SET GroupID = @GroupID,
                ClientID = @ClientID
            WHERE GroupMembersID = @Id;
            """;
        _executor.ExecuteNonQuery(sql, ("@Id", id), ("@GroupID", item.GroupID), ("@ClientID", item.ClientID));
    }

    // Удаляет запись о членстве по идентификатору
    public void Delete(int id)
    {
        const string sql = "DELETE FROM GroupMembers WHERE GroupMembersID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id));
    }

    // Возвращает всех участников указанной группы
    public List<GroupMembers> GetByGroupId(int groupId)
    {
        const string sql = "SELECT GroupMembersID, GroupID, ClientID FROM GroupMembers WHERE GroupID = @GroupID;";
        return _executor.ExecuteReader(sql, Map, ("@GroupID", groupId));
    }

    // Возвращает все группы, в которых состоит указанный клиент
    public List<GroupMembers> GetByClientId(int clientId)
    {
        const string sql = "SELECT GroupMembersID, GroupID, ClientID FROM GroupMembers WHERE ClientID = @ClientID;";
        return _executor.ExecuteReader(sql, Map, ("@ClientID", clientId));
    }

    // Ищет конкретную запись о членстве клиента в группе
    public GroupMembers? GetByGroupAndClient(int groupId, int clientId)
    {
        const string sql = """
            SELECT GroupMembersID, GroupID, ClientID
            FROM GroupMembers
            WHERE GroupID = @GroupID AND ClientID = @ClientID;
            """;
        return _executor.ReadSingle(sql, Map, ("@GroupID", groupId), ("@ClientID", clientId));
    }

    // Проверяет, состоит ли клиент в указанной группе
    public bool IsClientInGroup(int groupId, int clientId)
    {
        const string sql = "SELECT COUNT(1) FROM GroupMembers WHERE GroupID = @GroupID AND ClientID = @ClientID;";
        return _executor.Exists(sql, ("@GroupID", groupId), ("@ClientID", clientId));
    }

    // Добавляет клиента в группу, если он ещё не является её участником
    public void AddClientToGroup(int groupId, int clientId)
    {
        if (!IsClientInGroup(groupId, clientId))
        {
            Post(new GroupMembers { GroupID = groupId, ClientID = clientId });
        }
    }

    // Удаляет клиента из указанной группы
    public void RemoveClientFromGroup(int groupId, int clientId)
    {
        const string sql = "DELETE FROM GroupMembers WHERE GroupID = @GroupID AND ClientID = @ClientID;";
        _executor.ExecuteNonQuery(sql, ("@GroupID", groupId), ("@ClientID", clientId));
    }

    // Возвращает количество участников указанной группы
    public int GetCountByGroupId(int groupId)
    {
        const string sql = "SELECT COUNT(1) FROM GroupMembers WHERE GroupID = @GroupID;";
        return _executor.ExecuteScalar<int>(sql, ("@GroupID", groupId));
    }
}

