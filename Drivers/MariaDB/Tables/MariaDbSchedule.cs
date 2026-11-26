using System.Data;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;
using MySqlConnector;

using MyAPP.Drivers.MariaDB;

namespace MyAPP.Drivers.MariaDB.Tables;

// Таблица Schedule в MariaDB: описывает SQL-операции и передаёт их в MariaDbExecutor
public class MariaDbSchedule : ISсhedule
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS `Schedule` (
            `ScheduleID` INT NOT NULL AUTO_INCREMENT,
            `Day` DATE NOT NULL COMMENT 'Дата проведения: год от 2000 до 2100',
            `TimeSlot` TIME NOT NULL COMMENT 'Время проведения занятия',
            `RoomID` INT NOT NULL COMMENT 'Идентификатор зала (FK)',
            `GroupID` INT NOT NULL COMMENT 'Идентификатор учебной группы (FK)',
            `TrainerID` INT NOT NULL COMMENT 'Идентификатор тренера (FK)',
            `ClassTypesID` INT NOT NULL COMMENT 'Идентификатор типа занятия (FK)',
            PRIMARY KEY (`ScheduleID`),
            INDEX `idx_schedule_trainer_slot` (`Day`, `TimeSlot`, `TrainerID`),
            INDEX `idx_schedule_group_slot` (`Day`, `TimeSlot`, `GroupID`),
            INDEX `idx_schedule_room_slot` (`Day`, `TimeSlot`, `RoomID`),
            INDEX `idx_schedule_date` (`Day`),
            INDEX `idx_schedule_classtypes` (`ClassTypesID`),
            CONSTRAINT `fk_schedule_room` FOREIGN KEY (`RoomID`) REFERENCES `Rooms` (`RoomID`) ON DELETE CASCADE ON UPDATE CASCADE,
            CONSTRAINT `fk_schedule_group` FOREIGN KEY (`GroupID`) REFERENCES `StudyGroups` (`GroupID`) ON DELETE CASCADE ON UPDATE CASCADE,
            CONSTRAINT `fk_schedule_trainer` FOREIGN KEY (`TrainerID`) REFERENCES `Trainers` (`TrainerID`) ON DELETE CASCADE ON UPDATE CASCADE,
            CONSTRAINT `fk_schedule_classtypes` FOREIGN KEY (`ClassTypesID`) REFERENCES `ClassTypes` (`ClassTypesID`) ON DELETE CASCADE ON UPDATE CASCADE
        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Расписание занятий';
        """;

    private readonly MariaDbExecutor<Sсhedule> _executor;

    public int ScheduleID { get; set; }
    public DateOnly Day { get; set; }
    public TimeOnly TimeSlot { get; set; }
    public int RoomID { get; set; }
    public int GroupID { get; set; }
    public int TrainerID { get; set; }
    public int ClassTypesID { get; set; }

    // Создаёт обработчик таблицы Schedule с исполнителем MariaDbExecutor<Sсhedule>
    public MariaDbSchedule(MariaDbExecutor<Sсhedule> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Преобразует DateOnly в DateTime для передачи параметра DATE в MariaDB
    private static DateTime ToDbDate(DateOnly day)
    {
        return day.ToDateTime(TimeOnly.MinValue);
    }

    // Преобразует TimeOnly в TimeSpan для передачи параметра TIME в MariaDB
    private static TimeSpan ToDbTime(TimeOnly timeSlot)
    {
        return timeSlot.ToTimeSpan();
    }

    // Преобразует текущую строку MySqlDataReader в объект Sсhedule
    private static Sсhedule Map(MySqlDataReader reader)
    {
        return new Sсhedule
        {
            ScheduleID = reader.GetInt32("ScheduleID"),
            Day = DateOnly.FromDateTime(reader.GetDateTime("Day")),
            TimeSlot = TimeOnly.FromTimeSpan(reader.GetTimeSpan("TimeSlot")),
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
            ("@Day", ToDbDate(item.Day)),
            ("@TimeSlot", ToDbTime(item.TimeSlot)),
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
            ("@Day", ToDbDate(item.Day)),
            ("@TimeSlot", ToDbTime(item.TimeSlot)),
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
            ("@Day", ToDbDate(day)),
            ("@TimeSlot", ToDbTime(timeSlot)),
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
            ("@Day", ToDbDate(day)),
            ("@TimeSlot", ToDbTime(timeSlot)),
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
            ("@Day", ToDbDate(day)),
            ("@TimeSlot", ToDbTime(timeSlot)),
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
            ("@Day", ToDbDate(day)),
            ("@TimeSlot", ToDbTime(timeSlot)),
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
            ("@Day", ToDbDate(day)),
            ("@TimeSlot", ToDbTime(timeSlot)),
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
        return _executor.ExecuteReader(sql, Map, ("@Day", ToDbDate(day)));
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
            ("@StartDate", ToDbDate(startDate)),
            ("@EndDate", ToDbDate(endDate)));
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
            ("@Day", ToDbDate(day)));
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
            ("@Day", ToDbDate(day)));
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
            ("@Day", ToDbDate(day)));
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

