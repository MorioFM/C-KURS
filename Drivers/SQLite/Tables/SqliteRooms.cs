using System.Data;
using System.Globalization;
using Microsoft.Data.Sqlite;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;

using MyAPP.Drivers.SQLite;

namespace MyAPP.Drivers.SQLite.Tables;

// Таблица Rooms в SQLite: описывает SQL-операции и передаёт их в SqliteExecutor
public class SqliteRooms : IRoom
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS Rooms (
            RoomID INTEGER PRIMARY KEY AUTOINCREMENT,
            RoomName TEXT NOT NULL UNIQUE,
            RoomType TEXT NOT NULL
        );

        CREATE INDEX IF NOT EXISTS idx_rooms_type ON Rooms (RoomType);
        """;

    private readonly SqliteExecutor<Room> _executor;

    public int RoomID { get; set; }
    public string RoomName { get; set; } = string.Empty;
    public string RoomType { get; set; } = string.Empty;

    // Создаёт обработчик таблицы Rooms с исполнителем SqliteExecutor<Room>
    public SqliteRooms(SqliteExecutor<Room> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Преобразует текущую строку SqliteDataReader в объект Room
    private static Room Map(SqliteDataReader reader)
    {
        return new Room
        {
            RoomID = reader.GetInt32("RoomID"),
            RoomName = reader.GetString("RoomName"),
            RoomType = reader.GetString("RoomType")
        };
    }

    // Возвращает список всех залов
    public List<Room> Get()
    {
        const string sql = "SELECT RoomID, RoomName, RoomType FROM Rooms;";
        return _executor.ExecuteReader(sql, Map);
    }

    // Возвращает зал по идентификатору или null
    public Room? Get(int id)
    {
        const string sql = "SELECT RoomID, RoomName, RoomType FROM Rooms WHERE RoomID = @Id;";
        return _executor.ReadSingle(sql, Map, ("@Id", id));
    }

    // Добавляет новый зал
    public void Post(Room item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = "INSERT INTO Rooms (RoomName, RoomType) VALUES (@RoomName, @RoomType);";
        _executor.ExecuteNonQuery(sql, ("@RoomName", item.RoomName), ("@RoomType", item.RoomType));
    }

    // Обновляет данные зала по идентификатору
    public void Put(int id, Room item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = "UPDATE Rooms SET RoomName = @RoomName, RoomType = @RoomType WHERE RoomID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id), ("@RoomName", item.RoomName), ("@RoomType", item.RoomType));
    }

    // Удаляет зал по идентификатору
    public void Delete(int id)
    {
        const string sql = "DELETE FROM Rooms WHERE RoomID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id));
    }

    // Ищет зал по точному названию
    public Room? GetByName(string roomName)
    {
        const string sql = "SELECT RoomID, RoomName, RoomType FROM Rooms WHERE RoomName = @RoomName;";
        return _executor.ReadSingle(sql, Map, ("@RoomName", roomName));
    }

    // Возвращает все залы указанного типа
    public List<Room> GetByType(string roomType)
    {
        const string sql = "SELECT RoomID, RoomName, RoomType FROM Rooms WHERE RoomType = @RoomType;";
        return _executor.ExecuteReader(sql, Map, ("@RoomType", roomType));
    }

    // Возвращает залы, совместимые с указанным типом занятия
    public List<Room> GetCompatibleRooms(int classTypesId)
    {
        const string sql = """
            SELECT r.RoomID, r.RoomName, r.RoomType
            FROM Rooms r
            INNER JOIN RoomClassCompatibility rcc ON r.RoomID = rcc.RoomID
            WHERE rcc.ClassTypesID = @ClassTypesID;
            """;
        return _executor.ExecuteReader(sql, Map, ("@ClassTypesID", classTypesId));
    }

    // Проверяет, свободен ли зал в заданную дату и временной слот
    public bool IsRoomAvailable(int roomId, DateOnly day, TimeOnly timeSlot)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM Schedule
            WHERE RoomID = @RoomID AND Day = @Day AND TimeSlot = @TimeSlot;
            """;
        return !_executor.Exists(
            sql,
            ("@RoomID", roomId),
            ("@Day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("@TimeSlot", timeSlot.ToString("HH:mm:ss", CultureInfo.InvariantCulture)));
    }

    // Возвращает все залы, свободные в указанную дату и временной слот
    public List<Room> GetAvailableRooms(DateOnly day, TimeOnly timeSlot)
    {
        const string sql = """
            SELECT r.RoomID, r.RoomName, r.RoomType
            FROM Rooms r
            WHERE NOT EXISTS (
                SELECT 1
                FROM Schedule s
                WHERE s.RoomID = r.RoomID AND s.Day = @Day AND s.TimeSlot = @TimeSlot
            );
            """;
        return _executor.ExecuteReader(
            sql,
            Map,
            ("@Day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("@TimeSlot", timeSlot.ToString("HH:mm:ss", CultureInfo.InvariantCulture)));
    }

    // Возвращает залы, совместимые с типом занятия и свободные в указанный слот
    public List<Room> GetAvailableRoomsForClass(int classTypesId, DateOnly day, TimeOnly timeSlot)
    {
        const string sql = """
            SELECT r.RoomID, r.RoomName, r.RoomType
            FROM Rooms r
            INNER JOIN RoomClassCompatibility rcc ON r.RoomID = rcc.RoomID
            WHERE rcc.ClassTypesID = @ClassTypesID
              AND NOT EXISTS (
                  SELECT 1
                  FROM Schedule s
                  WHERE s.RoomID = r.RoomID AND s.Day = @Day AND s.TimeSlot = @TimeSlot
              );
            """;
        return _executor.ExecuteReader(
            sql,
            Map,
            ("@ClassTypesID", classTypesId),
            ("@Day", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("@TimeSlot", timeSlot.ToString("HH:mm:ss", CultureInfo.InvariantCulture)));
    }
}

