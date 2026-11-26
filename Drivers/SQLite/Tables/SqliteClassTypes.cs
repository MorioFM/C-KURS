using System.Data;
using Microsoft.Data.Sqlite;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;

using MyAPP.Drivers.SQLite;

namespace MyAPP.Drivers.SQLite.Tables;

// Таблица ClassTypes в SQLite: описывает SQL-операции и передаёт их в SqliteExecutor
public class SqliteClassTypes : IClassType
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS ClassTypes (
            ClassTypesID INTEGER PRIMARY KEY AUTOINCREMENT,
            ClassName TEXT NOT NULL UNIQUE
        );

        CREATE INDEX IF NOT EXISTS idx_classtypes_name ON ClassTypes (ClassName);
        """;

    private readonly SqliteExecutor<ClassType> _executor;

    public int ClassTypesID { get; set; }
    public string ClassName { get; set; } = string.Empty;

    // Создаёт обработчик таблицы ClassTypes с исполнителем SqliteExecutor<ClassType>
    public SqliteClassTypes(SqliteExecutor<ClassType> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Преобразует текущую строку SqliteDataReader в объект ClassType
    private static ClassType Map(SqliteDataReader reader)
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
        return _executor.ExecuteReader(sql, Map);
    }

    // Возвращает тип занятия по идентификатору или null
    public ClassType? Get(int id)
    {
        const string sql = "SELECT ClassTypesID, ClassName FROM ClassTypes WHERE ClassTypesID = @Id;";
        return _executor.ReadSingle(sql, Map, ("@Id", id));
    }

    // Добавляет новый тип занятия
    public void Post(ClassType item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = "INSERT INTO ClassTypes (ClassName) VALUES (@ClassName);";
        _executor.ExecuteNonQuery(sql, ("@ClassName", item.ClassName));
    }

    // Обновляет название типа занятия по идентификатору
    public void Put(int id, ClassType item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = "UPDATE ClassTypes SET ClassName = @ClassName WHERE ClassTypesID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id), ("@ClassName", item.ClassName));
    }

    // Удаляет тип занятия по идентификатору
    public void Delete(int id)
    {
        const string sql = "DELETE FROM ClassTypes WHERE ClassTypesID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id));
    }

    // Ищет тип занятия по точному названию
    public ClassType? GetByName(string className)
    {
        const string sql = "SELECT ClassTypesID, ClassName FROM ClassTypes WHERE ClassName = @ClassName;";
        return _executor.ReadSingle(sql, Map, ("@ClassName", className));
    }

    // Ищет типы занятий по частичному совпадению названия
    public List<ClassType> SearchByName(string searchPattern)
    {
        const string sql = "SELECT ClassTypesID, ClassName FROM ClassTypes WHERE ClassName LIKE @Pattern;";
        return _executor.ExecuteReader(sql, Map, ("@Pattern", $"%{searchPattern}%"));
    }

    // Проверяет существование типа занятия с указанным названием
    public bool ExistsByName(string className)
    {
        const string sql = "SELECT COUNT(1) FROM ClassTypes WHERE ClassName = @ClassName;";
        return _executor.Exists(sql, ("@ClassName", className));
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
        return _executor.ExecuteReader(sql, Map, ("@TrainerID", trainerId));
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
        return _executor.ExecuteReader(sql, Map, ("@RoomID", roomId));
    }
}

