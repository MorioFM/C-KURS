using System.Data;
using Microsoft.Data.Sqlite;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;

using MyAPP.Drivers.SQLite;

namespace MyAPP.Drivers.SQLite.Tables;

// Таблица RoomClassCompatibility в SQLite: описывает SQL-операции и передаёт их в SqliteExecutor
public class SqliteRoomClassCompatibility : IRoomClassCompatibility
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS RoomClassCompatibility (
            RoomClassCompatibilityID INTEGER PRIMARY KEY AUTOINCREMENT,
            RoomID INTEGER NOT NULL,
            ClassTypesID INTEGER NOT NULL,
            UNIQUE (RoomID, ClassTypesID),
            FOREIGN KEY (RoomID) REFERENCES Rooms (RoomID) ON DELETE CASCADE ON UPDATE CASCADE,
            FOREIGN KEY (ClassTypesID) REFERENCES ClassTypes (ClassTypesID) ON DELETE CASCADE ON UPDATE CASCADE
        );

        CREATE INDEX IF NOT EXISTS idx_roomclass_class ON RoomClassCompatibility (ClassTypesID);
        CREATE INDEX IF NOT EXISTS idx_roomclass_room ON RoomClassCompatibility (RoomID);
        """;

    private readonly SqliteExecutor<RoomClassCompatibility> _executor;

    public int RoomClassCompatibilityID { get; set; }
    public int RoomID { get; set; }
    public int ClassTypesID { get; set; }

    // Создаёт обработчик таблицы RoomClassCompatibility с исполнителем SqliteExecutor<RoomClassCompatibility>
    public SqliteRoomClassCompatibility(SqliteExecutor<RoomClassCompatibility> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Преобразует текущую строку SqliteDataReader в объект RoomClassCompatibility
    private static RoomClassCompatibility Map(SqliteDataReader reader)
    {
        return new RoomClassCompatibility
        {
            RoomClassCompatibilityID = reader.GetInt32("RoomClassCompatibilityID"),
            RoomID = reader.GetInt32("RoomID"),
            ClassTypesID = reader.GetInt32("ClassTypesID")
        };
    }

    // Возвращает все записи о совместимости залов и типов занятий
    public List<RoomClassCompatibility> Get()
    {
        const string sql = "SELECT RoomClassCompatibilityID, RoomID, ClassTypesID FROM RoomClassCompatibility;";
        return _executor.ExecuteReader(sql, Map);
    }

    // Возвращает запись о совместимости по идентификатору или null
    public RoomClassCompatibility? Get(int id)
    {
        const string sql = """
            SELECT RoomClassCompatibilityID, RoomID, ClassTypesID
            FROM RoomClassCompatibility
            WHERE RoomClassCompatibilityID = @Id;
            """;
        return _executor.ReadSingle(sql, Map, ("@Id", id));
    }

    // Добавляет запись о совместимости зала и типа занятия
    public void Post(RoomClassCompatibility item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            INSERT INTO RoomClassCompatibility (RoomID, ClassTypesID)
            VALUES (@RoomID, @ClassTypesID);
            """;
        _executor.ExecuteNonQuery(sql, ("@RoomID", item.RoomID), ("@ClassTypesID", item.ClassTypesID));
    }

    // Обновляет запись о совместимости по идентификатору
    public void Put(int id, RoomClassCompatibility item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            UPDATE RoomClassCompatibility
            SET RoomID = @RoomID,
                ClassTypesID = @ClassTypesID
            WHERE RoomClassCompatibilityID = @Id;
            """;
        _executor.ExecuteNonQuery(
            sql,
            ("@Id", id),
            ("@RoomID", item.RoomID),
            ("@ClassTypesID", item.ClassTypesID));
    }

    // Удаляет запись о совместимости по идентификатору
    public void Delete(int id)
    {
        const string sql = "DELETE FROM RoomClassCompatibility WHERE RoomClassCompatibilityID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id));
    }

    // Возвращает все совместимости для указанного зала
    public List<RoomClassCompatibility> GetByRoomId(int roomId)
    {
        const string sql = """
            SELECT RoomClassCompatibilityID, RoomID, ClassTypesID
            FROM RoomClassCompatibility
            WHERE RoomID = @RoomID;
            """;
        return _executor.ExecuteReader(sql, Map, ("@RoomID", roomId));
    }

    // Возвращает все совместимости для указанного типа занятия
    public List<RoomClassCompatibility> GetByClassTypeId(int classTypesId)
    {
        const string sql = """
            SELECT RoomClassCompatibilityID, RoomID, ClassTypesID
            FROM RoomClassCompatibility
            WHERE ClassTypesID = @ClassTypesID;
            """;
        return _executor.ExecuteReader(sql, Map, ("@ClassTypesID", classTypesId));
    }

    // Ищет конкретную связку зал и тип занятия
    public RoomClassCompatibility? GetByRoomAndClassType(int roomId, int classTypesId)
    {
        const string sql = """
            SELECT RoomClassCompatibilityID, RoomID, ClassTypesID
            FROM RoomClassCompatibility
            WHERE RoomID = @RoomID AND ClassTypesID = @ClassTypesID;
            """;
        return _executor.ReadSingle(sql, Map, ("@RoomID", roomId), ("@ClassTypesID", classTypesId));
    }

    // Проверяет совместимость указанного зала с типом занятия
    public bool IsCompatible(int roomId, int classTypesId)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM RoomClassCompatibility
            WHERE RoomID = @RoomID AND ClassTypesID = @ClassTypesID;
            """;
        return _executor.Exists(sql, ("@RoomID", roomId), ("@ClassTypesID", classTypesId));
    }

    // Добавляет совместимость зала и типа занятия, если связка ещё не создана
    public void AddCompatibility(int roomId, int classTypesId)
    {
        if (!IsCompatible(roomId, classTypesId))
        {
            Post(new RoomClassCompatibility { RoomID = roomId, ClassTypesID = classTypesId });
        }
    }

    // Удаляет совместимость зала и типа занятия
    public void RemoveCompatibility(int roomId, int classTypesId)
    {
        const string sql = """
            DELETE FROM RoomClassCompatibility
            WHERE RoomID = @RoomID AND ClassTypesID = @ClassTypesID;
            """;
        _executor.ExecuteNonQuery(sql, ("@RoomID", roomId), ("@ClassTypesID", classTypesId));
    }
}

