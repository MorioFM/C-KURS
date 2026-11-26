using System.Data;
using System.Globalization;
using Microsoft.Data.Sqlite;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;

using MyAPP.Drivers.SQLite;

namespace MyAPP.Drivers.SQLite.Tables;

// Таблица Schedule в SQLite: описывает SQL-операции и передаёт их в SqliteExecutor
public class SqliteSchedule : ISсhedule
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS Schedule (
            ScheduleID INTEGER PRIMARY KEY AUTOINCREMENT,
            Day TEXT NOT NULL,
            TimeSlot TEXT NOT NULL,
            RoomID INTEGER NOT NULL,
            GroupID INTEGER NOT NULL,
            TrainerID INTEGER NOT NULL,
            ClassTypesID INTEGER NOT NULL,
            FOREIGN KEY (RoomID) REFERENCES Rooms (RoomID) ON DELETE CASCADE ON UPDATE CASCADE,
            FOREIGN KEY (GroupID) REFERENCES StudyGroups (GroupID) ON DELETE CASCADE ON UPDATE CASCADE,
            FOREIGN KEY (TrainerID) REFERENCES Trainers (TrainerID) ON DELETE CASCADE ON UPDATE CASCADE,
            FOREIGN KEY (ClassTypesID) REFERENCES ClassTypes (ClassTypesID) ON DELETE CASCADE ON UPDATE CASCADE
        );

        CREATE INDEX IF NOT EXISTS idx_schedule_trainer_slot ON Schedule (Day, TimeSlot, TrainerID);
        CREATE INDEX IF NOT EXISTS idx_schedule_group_slot ON Schedule (Day, TimeSlot, GroupID);
        CREATE INDEX IF NOT EXISTS idx_schedule_room_slot ON Schedule (Day, TimeSlot, RoomID);
        CREATE INDEX IF NOT EXISTS idx_schedule_date ON Schedule (Day);
        CREATE INDEX IF NOT EXISTS idx_schedule_classtypes ON Schedule (ClassTypesID);
        """;

    private readonly SqliteExecutor<Sсhedule> _executor;

    public int ScheduleID { get; set; }
    public DateOnly Day { get; set; }
    public TimeOnly TimeSlot { get; set; }
    public int RoomID { get; set; }
    public int GroupID { get; set; }
    public int TrainerID { get; set; }
    public int ClassTypesID { get; set; }

    // Создаёт обработчик таблицы Schedule с исполнителем SqliteExecutor<Sсhedule>
    public SqliteSchedule(SqliteExecutor<Sсhedule> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Форматирует дату в строковый формат SQLite (yyyy-MM-dd)
    private static string FormatDay(DateOnly day)
    {
        return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    // Форматирует время в строковый формат SQLite (HH:mm:ss)
    private static string FormatTime(TimeOnly timeSlot)
    {
        return timeSlot.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    }

    // Преобразует текущую строку SqliteDataReader в объект Sсhedule
    private static Sсhedule Map(SqliteDataReader reader)
    {
        return new Sсhedule
        {
            ScheduleID = reader.GetInt32("ScheduleID"),
            Day = DateOnly.Parse(reader.GetString("Day"), CultureInfo.InvariantCulture),
            TimeSlot = TimeOnly.Parse(reader.GetString("TimeSlot"), CultureInfo.InvariantCulture),
            RoomID = reader.GetInt32("RoomID"),
            GroupID = reader.GetInt32("GroupID"),
            TrainerID = reader.GetInt32("TrainerID"),
            ClassTypesID = reader.GetInt32("ClassTypesID")
        };
    }

    // Возвращает все записи расписания
    public List<Sсhedule> Get()
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule;
            """;
        return _executor.ExecuteReader(sql, Map);
    }

    // Возвращает запись расписания по идентификатору или null
    public Sсhedule? Get(int id)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE ScheduleID = @Id;
            """;
        return _executor.ReadSingle(sql, Map, ("@Id", id));
    }

    // Добавляет новую запись в расписание
    public void Post(Sсhedule item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            INSERT INTO Schedule (Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID)
            VALUES (@Day, @TimeSlot, @RoomID, @GroupID, @TrainerID, @ClassTypesID);
            """;
        _executor.ExecuteNonQuery(
            sql,
            ("@Day", FormatDay(item.Day)),
            ("@TimeSlot", FormatTime(item.TimeSlot)),
            ("@RoomID", item.RoomID),
            ("@GroupID", item.GroupID),
            ("@TrainerID", item.TrainerID),
            ("@ClassTypesID", item.ClassTypesID));
    }

    // Обновляет запись расписания по идентификатору
    public void Put(int id, Sсhedule item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            UPDATE Schedule
            SET Day = @Day,
                TimeSlot = @TimeSlot,
                RoomID = @RoomID,
                GroupID = @GroupID,
                TrainerID = @TrainerID,
                ClassTypesID = @ClassTypesID
            WHERE ScheduleID = @Id;
            """;
        _executor.ExecuteNonQuery(
            sql,
            ("@Id", id),
            ("@Day", FormatDay(item.Day)),
            ("@TimeSlot", FormatTime(item.TimeSlot)),
            ("@RoomID", item.RoomID),
            ("@GroupID", item.GroupID),
            ("@TrainerID", item.TrainerID),
            ("@ClassTypesID", item.ClassTypesID));
    }

    // Удаляет запись расписания по идентификатору
    public void Delete(int id)
    {
        const string sql = "DELETE FROM Schedule WHERE ScheduleID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id));
    }

    // Ищет занятие тренера в указанную дату и временной слот
    public Sсhedule? GetByTrainerSlot(DateOnly day, TimeOnly timeSlot, int trainerId)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE Day = @Day AND TimeSlot = @TimeSlot AND TrainerID = @TrainerID;
            """;
        return _executor.ReadSingle(
            sql,
            Map,
            ("@Day", FormatDay(day)),
            ("@TimeSlot", FormatTime(timeSlot)),
            ("@TrainerID", trainerId));
    }

    // Проверяет, занят ли тренер в указанный слот времени
    public bool IsTrainerBusy(DateOnly day, TimeOnly timeSlot, int trainerId)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM Schedule
            WHERE Day = @Day AND TimeSlot = @TimeSlot AND TrainerID = @TrainerID;
            """;
        return _executor.Exists(
            sql,
            ("@Day", FormatDay(day)),
            ("@TimeSlot", FormatTime(timeSlot)),
            ("@TrainerID", trainerId));
    }

    // Ищет занятие группы в указанную дату и временной слот
    public Sсhedule? GetByGroupSlot(DateOnly day, TimeOnly timeSlot, int groupId)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE Day = @Day AND TimeSlot = @TimeSlot AND GroupID = @GroupID;
            """;
        return _executor.ReadSingle(
            sql,
            Map,
            ("@Day", FormatDay(day)),
            ("@TimeSlot", FormatTime(timeSlot)),
            ("@GroupID", groupId));
    }

    // Проверяет, занята ли группа в указанный слот времени
    public bool IsGroupBusy(DateOnly day, TimeOnly timeSlot, int groupId)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM Schedule
            WHERE Day = @Day AND TimeSlot = @TimeSlot AND GroupID = @GroupID;
            """;
        return _executor.Exists(
            sql,
            ("@Day", FormatDay(day)),
            ("@TimeSlot", FormatTime(timeSlot)),
            ("@GroupID", groupId));
    }

    // Проверяет, занят ли зал в указанный слот времени
    public bool IsRoomOccupied(DateOnly day, TimeOnly timeSlot, int roomId)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM Schedule
            WHERE Day = @Day AND TimeSlot = @TimeSlot AND RoomID = @RoomID;
            """;
        return _executor.Exists(
            sql,
            ("@Day", FormatDay(day)),
            ("@TimeSlot", FormatTime(timeSlot)),
            ("@RoomID", roomId));
    }

    // Возвращает все занятия на указанную дату
    public List<Sсhedule> GetByDate(DateOnly day)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE Day = @Day
            ORDER BY TimeSlot;
            """;
        return _executor.ExecuteReader(sql, Map, ("@Day", FormatDay(day)));
    }

    // Возвращает расписание за указанный диапазон дат включительно
    public List<Sсhedule> GetByDateRange(DateOnly startDate, DateOnly endDate)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE Day >= @StartDate AND Day <= @EndDate
            ORDER BY Day, TimeSlot;
            """;
        return _executor.ExecuteReader(
            sql,
            Map,
            ("@StartDate", FormatDay(startDate)),
            ("@EndDate", FormatDay(endDate)));
    }

    // Возвращает все занятия конкретного тренера
    public List<Sсhedule> GetByTrainerId(int trainerId)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE TrainerID = @TrainerID
            ORDER BY Day, TimeSlot;
            """;
        return _executor.ExecuteReader(sql, Map, ("@TrainerID", trainerId));
    }

    // Возвращает занятия тренера на конкретную дату
    public List<Sсhedule> GetByTrainerAndDate(int trainerId, DateOnly day)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE TrainerID = @TrainerID AND Day = @Day
            ORDER BY TimeSlot;
            """;
        return _executor.ExecuteReader(
            sql,
            Map,
            ("@TrainerID", trainerId),
            ("@Day", FormatDay(day)));
    }

    // Возвращает все занятия конкретной учебной группы
    public List<Sсhedule> GetByGroupId(int groupId)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE GroupID = @GroupID
            ORDER BY Day, TimeSlot;
            """;
        return _executor.ExecuteReader(sql, Map, ("@GroupID", groupId));
    }

    // Возвращает занятия группы на конкретную дату
    public List<Sсhedule> GetByGroupAndDate(int groupId, DateOnly day)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE GroupID = @GroupID AND Day = @Day
            ORDER BY TimeSlot;
            """;
        return _executor.ExecuteReader(
            sql,
            Map,
            ("@GroupID", groupId),
            ("@Day", FormatDay(day)));
    }

    // Возвращает все занятия в конкретном зале
    public List<Sсhedule> GetByRoomId(int roomId)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE RoomID = @RoomID
            ORDER BY Day, TimeSlot;
            """;
        return _executor.ExecuteReader(sql, Map, ("@RoomID", roomId));
    }

    // Возвращает занятия в указанном зале на конкретную дату
    public List<Sсhedule> GetByRoomAndDate(int roomId, DateOnly day)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE RoomID = @RoomID AND Day = @Day
            ORDER BY TimeSlot;
            """;
        return _executor.ExecuteReader(
            sql,
            Map,
            ("@RoomID", roomId),
            ("@Day", FormatDay(day)));
    }

    // Возвращает все занятия по указанному типу занятия
    public List<Sсhedule> GetByClassTypeId(int classTypesId)
    {
        const string sql = """
            SELECT ScheduleID, Day, TimeSlot, RoomID, GroupID, TrainerID, ClassTypesID
            FROM Schedule
            WHERE ClassTypesID = @ClassTypesID
            ORDER BY Day, TimeSlot;
            """;
        return _executor.ExecuteReader(sql, Map, ("@ClassTypesID", classTypesId));
    }
}

