using System.Data;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;
using MySqlConnector;

using MyAPP.Drivers.MariaDB;

namespace MyAPP.Drivers.MariaDB.Tables;

// Таблица Trainers в MariaDB: описывает SQL-операции и передаёт их в MariaDbExecutor
public class MariaDbTrainers : ITrainer
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS `Trainers` (
            `TrainerID` INT NOT NULL AUTO_INCREMENT,
            `FullName` VARCHAR(100) NOT NULL COMMENT 'ФИО тренера: от 2 до 100 символов',
            `PhoneNumber` VARCHAR(20) NOT NULL COMMENT 'Номер телефона: от 7 до 20 символов',
            `PassportData` VARCHAR(30) NOT NULL COMMENT 'Паспортные данные: от 6 до 30 символов',
            `DateBirth` DATE NOT NULL COMMENT 'Дата рождения: возраст от 18 до 100 лет',
            PRIMARY KEY (`TrainerID`),
            UNIQUE KEY `uq_trainers_passport` (`PassportData`),
            INDEX `idx_trainers_phone` (`PhoneNumber`),
            INDEX `idx_trainers_fullname` (`FullName`)
        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Тренеры фитнес-центра';
        """;

    private readonly MariaDbExecutor<Trainer> _executor;

    public int TrainerID { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string PassportData { get; set; } = string.Empty;
    public DateTime DateBirth { get; set; }

    // Создаёт обработчик таблицы Trainers с исполнителем MariaDbExecutor<Trainer>
    public MariaDbTrainers(MariaDbExecutor<Trainer> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Преобразует текущую строку MySqlDataReader в объект Trainer
    private static Trainer Map(MySqlDataReader reader)
    {
        return new Trainer
        {
            TrainerID = reader.GetInt32("TrainerID"),
            FullName = reader.GetString("FullName"),
            PhoneNumber = reader.GetString("PhoneNumber"),
            PassportData = reader.GetString("PassportData"),
            DateBirth = reader.GetDateTime("DateBirth")
        };
    }

    // Возвращает список всех тренеров
    public List<Trainer> Get()
    {
        const string sql = "SELECT TrainerID, FullName, PhoneNumber, PassportData, DateBirth FROM Trainers;";
        return _executor.ExecuteReader(sql, Map);
    }

    // Возвращает тренера по идентификатору или null
    public Trainer? Get(int id)
    {
        const string sql = """
            SELECT TrainerID, FullName, PhoneNumber, PassportData, DateBirth
            FROM Trainers
            WHERE TrainerID = @Id;
            """;
        return _executor.ReadSingle(sql, Map, ("@Id", id));
    }

    // Добавляет нового тренера
    public void Post(Trainer item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            INSERT INTO Trainers (FullName, PhoneNumber, PassportData, DateBirth)
            VALUES (@FullName, @PhoneNumber, @PassportData, @DateBirth);
            """;
        _executor.ExecuteNonQuery(
            sql,
            ("@FullName", item.FullName),
            ("@PhoneNumber", item.PhoneNumber),
            ("@PassportData", item.PassportData),
            ("@DateBirth", item.DateBirth.Date));
    }

    // Обновляет данные тренера по идентификатору
    public void Put(int id, Trainer item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            UPDATE Trainers
            SET FullName = @FullName,
                PhoneNumber = @PhoneNumber,
                PassportData = @PassportData,
                DateBirth = @DateBirth
            WHERE TrainerID = @Id;
            """;
        _executor.ExecuteNonQuery(
            sql,
            ("@Id", id),
            ("@FullName", item.FullName),
            ("@PhoneNumber", item.PhoneNumber),
            ("@PassportData", item.PassportData),
            ("@DateBirth", item.DateBirth.Date));
    }

    // Удаляет тренера по идентификатору
    public void Delete(int id)
    {
        const string sql = "DELETE FROM Trainers WHERE TrainerID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id));
    }

    // Ищет тренера по точному номеру телефона
    public Trainer? GetByPhoneNumber(string phoneNumber)
    {
        const string sql = """
            SELECT TrainerID, FullName, PhoneNumber, PassportData, DateBirth
            FROM Trainers
            WHERE PhoneNumber = @PhoneNumber;
            """;
        return _executor.ReadSingle(sql, Map, ("@PhoneNumber", phoneNumber));
    }

    // Ищет тренера по паспортным данным
    public Trainer? GetByPassportData(string passportData)
    {
        const string sql = """
            SELECT TrainerID, FullName, PhoneNumber, PassportData, DateBirth
            FROM Trainers
            WHERE PassportData = @PassportData;
            """;
        return _executor.ReadSingle(sql, Map, ("@PassportData", passportData));
    }

    // Ищет тренеров по частичному совпадению ФИО
    public List<Trainer> SearchByFullName(string fullName)
    {
        const string sql = """
            SELECT TrainerID, FullName, PhoneNumber, PassportData, DateBirth
            FROM Trainers
            WHERE FullName LIKE @Pattern;
            """;
        return _executor.ExecuteReader(sql, Map, ("@Pattern", $"%{fullName}%"));
    }

    // Возвращает тренеров, имеющих квалификацию по указанному типу занятия
    public List<Trainer> GetByClassTypeId(int classTypesId)
    {
        const string sql = """
            SELECT t.TrainerID, t.FullName, t.PhoneNumber, t.PassportData, t.DateBirth
            FROM Trainers t
            INNER JOIN TrainerSpecialities ts ON t.TrainerID = ts.TrainerID
            WHERE ts.ClassTypesID = @ClassTypesID;
            """;
        return _executor.ExecuteReader(sql, Map, ("@ClassTypesID", classTypesId));
    }

    // Возвращает тренеров, которые ведут занятия у указанной группы
    public List<Trainer> GetByGroupId(int groupId)
    {
        const string sql = """
            SELECT DISTINCT t.TrainerID, t.FullName, t.PhoneNumber, t.PassportData, t.DateBirth
            FROM Trainers t
            INNER JOIN Schedule s ON t.TrainerID = s.TrainerID
            WHERE s.GroupID = @GroupID;
            """;
        return _executor.ExecuteReader(sql, Map, ("@GroupID", groupId));
    }

    // Проверяет, свободен ли тренер в указанную дату и временной слот
    public bool IsTrainerAvailable(int trainerId, DateOnly day, TimeOnly timeSlot)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM Schedule
            WHERE TrainerID = @TrainerID AND Day = @Day AND TimeSlot = @TimeSlot;
            """;
        return !_executor.Exists(
            sql,
            ("@TrainerID", trainerId),
            ("@Day", day.ToDateTime(TimeOnly.MinValue)),
            ("@TimeSlot", timeSlot.ToTimeSpan()));
    }

    // Возвращает список тренеров, свободных в указанный день и временной слот
    public List<Trainer> GetAvailableTrainers(DateOnly day, TimeOnly timeSlot)
    {
        const string sql = """
            SELECT t.TrainerID, t.FullName, t.PhoneNumber, t.PassportData, t.DateBirth
            FROM Trainers t
            WHERE NOT EXISTS (
                SELECT 1
                FROM Schedule s
                WHERE s.TrainerID = t.TrainerID AND s.Day = @Day AND s.TimeSlot = @TimeSlot
            );
            """;
        return _executor.ExecuteReader(
            sql,
            Map,
            ("@Day", day.ToDateTime(TimeOnly.MinValue)),
            ("@TimeSlot", timeSlot.ToTimeSpan()));
    }
}

