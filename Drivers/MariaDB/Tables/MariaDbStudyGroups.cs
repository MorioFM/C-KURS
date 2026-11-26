using System.Data;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;
using MySqlConnector;

using MyAPP.Drivers.MariaDB;

namespace MyAPP.Drivers.MariaDB.Tables;

// Таблица StudyGroups в MariaDB: описывает SQL-операции и передаёт их в MariaDbExecutor
public class MariaDbStudyGroups : IStudyGroup
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS `StudyGroups` (
            `GroupID` INT NOT NULL AUTO_INCREMENT,
            `GroupName` VARCHAR(50) NOT NULL COMMENT 'Название группы: от 2 до 50 символов',
            PRIMARY KEY (`GroupID`),
            UNIQUE KEY `uq_studygroups_name` (`GroupName`)
        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Учебные группы';
        """;

    private readonly MariaDbExecutor<StudyGroup> _executor;

    public int GroupID { get; set; }
    public string GroupName { get; set; } = string.Empty;

    // Создаёт обработчик таблицы StudyGroups с исполнителем MariaDbExecutor<StudyGroup>
    public MariaDbStudyGroups(MariaDbExecutor<StudyGroup> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Преобразует текущую строку MySqlDataReader в объект StudyGroup
    private static StudyGroup Map(MySqlDataReader reader)
    {
        return new StudyGroup
        {
            GroupID = reader.GetInt32("GroupID"),
            GroupName = reader.GetString("GroupName")
        };
    }

    // Возвращает список всех учебных групп
    public List<StudyGroup> Get()
    {
        const string sql = "SELECT GroupID, GroupName FROM StudyGroups;";
        return _executor.ExecuteReader(sql, Map);
    }

    // Возвращает учебную группу по идентификатору или null
    public StudyGroup? Get(int id)
    {
        const string sql = "SELECT GroupID, GroupName FROM StudyGroups WHERE GroupID = @Id;";
        return _executor.ReadSingle(sql, Map, ("@Id", id));
    }

    // Добавляет новую учебную группу
    public void Post(StudyGroup item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = "INSERT INTO StudyGroups (GroupName) VALUES (@GroupName);";
        _executor.ExecuteNonQuery(sql, ("@GroupName", item.GroupName));
    }

    // Обновляет название учебной группы по идентификатору
    public void Put(int id, StudyGroup item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = "UPDATE StudyGroups SET GroupName = @GroupName WHERE GroupID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id), ("@GroupName", item.GroupName));
    }

    // Удаляет учебную группу по идентификатору
    public void Delete(int id)
    {
        const string sql = "DELETE FROM StudyGroups WHERE GroupID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id));
    }

    // Ищет учебную группу по точному названию
    public StudyGroup? GetByName(string groupName)
    {
        const string sql = "SELECT GroupID, GroupName FROM StudyGroups WHERE GroupName = @GroupName;";
        return _executor.ReadSingle(sql, Map, ("@GroupName", groupName));
    }

    // Ищет учебные группы по частичному совпадению названия
    public List<StudyGroup> SearchByName(string searchPattern)
    {
        const string sql = "SELECT GroupID, GroupName FROM StudyGroups WHERE GroupName LIKE @Pattern;";
        return _executor.ExecuteReader(sql, Map, ("@Pattern", $"%{searchPattern}%"));
    }

    // Возвращает учебные группы, в которых состоит указанный клиент
    public List<StudyGroup> GetByClientId(int clientId)
    {
        const string sql = """
            SELECT sg.GroupID, sg.GroupName
            FROM StudyGroups sg
            INNER JOIN GroupMembers gm ON sg.GroupID = gm.GroupID
            WHERE gm.ClientID = @ClientID;
            """;
        return _executor.ExecuteReader(sql, Map, ("@ClientID", clientId));
    }

    // Возвращает учебные группы, с которыми занимается указанный тренер по расписанию
    public List<StudyGroup> GetByTrainerId(int trainerId)
    {
        const string sql = """
            SELECT DISTINCT sg.GroupID, sg.GroupName
            FROM StudyGroups sg
            INNER JOIN Schedule s ON sg.GroupID = s.GroupID
            WHERE s.TrainerID = @TrainerID;
            """;
        return _executor.ExecuteReader(sql, Map, ("@TrainerID", trainerId));
    }

    // Проверяет существование группы с указанным названием
    public bool ExistsByName(string groupName)
    {
        const string sql = "SELECT COUNT(1) FROM StudyGroups WHERE GroupName = @GroupName;";
        return _executor.Exists(sql, ("@GroupName", groupName));
    }

    // Возвращает количество участников в учебной группе
    public int GetMembersCount(int groupId)
    {
        const string sql = "SELECT COUNT(1) FROM GroupMembers WHERE GroupID = @GroupID;";
        return _executor.ExecuteScalar<int>(sql, ("@GroupID", groupId));
    }
}

