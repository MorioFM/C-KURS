using System.Data;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;
using MySqlConnector;

using MyAPP.Drivers.MariaDB;

namespace MyAPP.Drivers.MariaDB.Tables;

// Таблица ClassTypes в MariaDB: описывает SQL-операции и передаёт их в DAO
public class MariaDbClassTypes : IClassType
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS `ClassTypes` (
            `ClassTypesID` INT NOT NULL AUTO_INCREMENT,
            `ClassName` VARCHAR(50) NOT NULL COMMENT 'Название типа занятия: от 2 до 50 символов',
            PRIMARY KEY (`ClassTypesID`),
            UNIQUE KEY `uq_classtypes_name` (`ClassName`),
            INDEX `idx_classtypes_name` (`ClassName`)
        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Типы занятий / программы фитнес-центра';
        """;

    public int ClassTypesID { get; set; }
    public string ClassName { get; set; } = string.Empty;

    // Преобразует текущую строку MySqlDataReader в объект ClassType
    private static ClassType Map(MySqlDataReader reader)
    {
        return new ClassType
        {
            ClassTypesID = reader.GetInt32("ClassTypesID"),
            ClassName = reader.GetString("ClassName")
        };
    }

    // Возвращает список всех типов занятий
    public List<ClassType> Get()
    {
        const string sql = "SELECT ClassTypesID, ClassName FROM ClassTypes;";
        return DAO.Instance.ExecuteReader(sql, Map);
    }

    // Возвращает тип занятия по идентификатору или null
    public ClassType? Get(int id)
    {
        const string sql = "SELECT ClassTypesID, ClassName FROM ClassTypes WHERE ClassTypesID = @Id;";
        return DAO.Instance.ReadSingle(sql, Map, ("@Id", id));
    }

    // Добавляет новый тип занятия
    public void Post(ClassType item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = "INSERT INTO ClassTypes (ClassName) VALUES (@ClassName);";
        DAO.Instance.ExecuteNonQuery(sql, ("@ClassName", item.ClassName));
    }

    // Обновляет название типа занятия по идентификатору
    public void Put(int id, ClassType item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = "UPDATE ClassTypes SET ClassName = @ClassName WHERE ClassTypesID = @Id;";
        DAO.Instance.ExecuteNonQuery(sql, ("@Id", id), ("@ClassName", item.ClassName));
    }

    // Удаляет тип занятия по идентификатору
    public void Delete(int id)
    {
        const string sql = "DELETE FROM ClassTypes WHERE ClassTypesID = @Id;";
        DAO.Instance.ExecuteNonQuery(sql, ("@Id", id));
    }

    // Ищет тип занятия по точному названию
    public ClassType? GetByName(string className)
    {
        const string sql = "SELECT ClassTypesID, ClassName FROM ClassTypes WHERE ClassName = @ClassName;";
        return DAO.Instance.ReadSingle(sql, Map, ("@ClassName", className));
    }

    // Ищет типы занятий по частичному совпадению названия
    public List<ClassType> SearchByName(string searchPattern)
    {
        const string sql = "SELECT ClassTypesID, ClassName FROM ClassTypes WHERE ClassName LIKE @Pattern;";
        return DAO.Instance.ExecuteReader(sql, Map, ("@Pattern", $"%{searchPattern}%"));
    }

    // Проверяет существование типа занятия с указанным названием
    public bool ExistsByName(string className)
    {
        const string sql = "SELECT COUNT(1) FROM ClassTypes WHERE ClassName = @ClassName;";
        return DAO.Instance.Exists(sql, ("@ClassName", className));
    }

    // Возвращает типы занятий, закреплённые за указанным тренером
    public List<ClassType> GetByTrainerId(int trainerId)
    {
        const string sql = """
            SELECT ct.ClassTypesID, ct.ClassName
            FROM ClassTypes ct
            INNER JOIN TrainerSpecialities ts ON ct.ClassTypesID = ts.ClassTypesID
            WHERE ts.TrainerID = @TrainerID;
            """;
        return DAO.Instance.ExecuteReader(sql, Map, ("@TrainerID", trainerId));
    }

    // Возвращает типы занятий, совместимые с указанным залом
    public List<ClassType> GetByRoomId(int roomId)
    {
        const string sql = """
            SELECT ct.ClassTypesID, ct.ClassName
            FROM ClassTypes ct
            INNER JOIN RoomClassCompatibility rcc ON ct.ClassTypesID = rcc.ClassTypesID
            WHERE rcc.RoomID = @RoomID;
            """;
        return DAO.Instance.ExecuteReader(sql, Map, ("@RoomID", roomId));
    }
}

