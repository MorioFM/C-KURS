using System.Data;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;
using MySqlConnector;

using MyAPP.Drivers.MariaDB;

namespace MyAPP.Drivers.MariaDB.Tables;

// Таблица TrainerSpecialities в MariaDB: описывает SQL-операции и передаёт их в MariaDbExecutor
public class MariaDbTrainerSpecialities : ITrainerSpeciality
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS `TrainerSpecialities` (
            `TrainerSpecialitiesID` INT NOT NULL AUTO_INCREMENT,
            `TrainerID` INT NOT NULL COMMENT 'Идентификатор тренера (FK)',
            `ClassTypesID` INT NOT NULL COMMENT 'Идентификатор типа занятия (FK)',
            PRIMARY KEY (`TrainerSpecialitiesID`),
            UNIQUE KEY `uq_trainerspecialities_trainer_class` (`TrainerID`, `ClassTypesID`),
            INDEX `idx_trainerspecialities_trainer` (`TrainerID`),
            INDEX `idx_trainerspeciality_class` (`ClassTypesID`),
            CONSTRAINT `fk_trainerspecialities_trainer` FOREIGN KEY (`TrainerID`) REFERENCES `Trainers` (`TrainerID`) ON DELETE CASCADE ON UPDATE CASCADE,
            CONSTRAINT `fk_trainerspecialities_class` FOREIGN KEY (`ClassTypesID`) REFERENCES `ClassTypes` (`ClassTypesID`) ON DELETE CASCADE ON UPDATE CASCADE
        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Квалификации тренеров (M:N)';
        """;

    private readonly MariaDbExecutor<TrainerSpeciality> _executor;

    public int TrainerSpecialitiesID { get; set; }
    public int TrainerID { get; set; }
    public int ClassTypesID { get; set; }

    // Создаёт обработчик таблицы TrainerSpecialities с исполнителем MariaDbExecutor<TrainerSpeciality>
    public MariaDbTrainerSpecialities(MariaDbExecutor<TrainerSpeciality> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Преобразует текущую строку MySqlDataReader в объект TrainerSpeciality
    private static TrainerSpeciality Map(MySqlDataReader reader)
    {
        return new TrainerSpeciality
        {
            TrainerSpecialitiesID = reader.GetInt32("TrainerSpecialitiesID"),
            TrainerID = reader.GetInt32("TrainerID"),
            ClassTypesID = reader.GetInt32("ClassTypesID")
        };
    }

    // Возвращает все записи о квалификациях тренеров
    public List<TrainerSpeciality> Get()
    {
        const string sql = "SELECT TrainerSpecialitiesID, TrainerID, ClassTypesID FROM TrainerSpecialities;";
        return _executor.ExecuteReader(sql, Map);
    }

    // Возвращает запись о квалификации по идентификатору или null
    public TrainerSpeciality? Get(int id)
    {
        const string sql = """
            SELECT TrainerSpecialitiesID, TrainerID, ClassTypesID
            FROM TrainerSpecialities
            WHERE TrainerSpecialitiesID = @Id;
            """;
        return _executor.ReadSingle(sql, Map, ("@Id", id));
    }

    // Добавляет запись о квалификации тренера
    public void Post(TrainerSpeciality item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            INSERT INTO TrainerSpecialities (TrainerID, ClassTypesID)
            VALUES (@TrainerID, @ClassTypesID);
            """;
        _executor.ExecuteNonQuery(sql, ("@TrainerID", item.TrainerID), ("@ClassTypesID", item.ClassTypesID));
    }

    // Обновляет запись о квалификации тренера по идентификатору
    public void Put(int id, TrainerSpeciality item)
    {
        ArgumentNullException.ThrowIfNull(item);
        const string sql = """
            UPDATE TrainerSpecialities
            SET TrainerID = @TrainerID,
                ClassTypesID = @ClassTypesID
            WHERE TrainerSpecialitiesID = @Id;
            """;
        _executor.ExecuteNonQuery(
            sql,
            ("@Id", id),
            ("@TrainerID", item.TrainerID),
            ("@ClassTypesID", item.ClassTypesID));
    }

    // Удаляет запись о квалификации по идентификатору
    public void Delete(int id)
    {
        const string sql = "DELETE FROM TrainerSpecialities WHERE TrainerSpecialitiesID = @Id;";
        _executor.ExecuteNonQuery(sql, ("@Id", id));
    }

    // Возвращает все квалификации указанного тренера
    public List<TrainerSpeciality> GetByTrainerId(int trainerId)
    {
        const string sql = """
            SELECT TrainerSpecialitiesID, TrainerID, ClassTypesID
            FROM TrainerSpecialities
            WHERE TrainerID = @TrainerID;
            """;
        return _executor.ExecuteReader(sql, Map, ("@TrainerID", trainerId));
    }

    // Возвращает все записи о тренерах, закреплённых за типом занятия
    public List<TrainerSpeciality> GetByClassTypeId(int classTypesId)
    {
        const string sql = """
            SELECT TrainerSpecialitiesID, TrainerID, ClassTypesID
            FROM TrainerSpecialities
            WHERE ClassTypesID = @ClassTypesID;
            """;
        return _executor.ExecuteReader(sql, Map, ("@ClassTypesID", classTypesId));
    }

    // Ищет конкретную связку тренер и тип занятия
    public TrainerSpeciality? GetByTrainerAndClassType(int trainerId, int classTypesId)
    {
        const string sql = """
            SELECT TrainerSpecialitiesID, TrainerID, ClassTypesID
            FROM TrainerSpecialities
            WHERE TrainerID = @TrainerID AND ClassTypesID = @ClassTypesID;
            """;
        return _executor.ReadSingle(sql, Map, ("@TrainerID", trainerId), ("@ClassTypesID", classTypesId));
    }

    // Проверяет наличие у тренера квалификации для указанного типа занятия
    public bool HasSpeciality(int trainerId, int classTypesId)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM TrainerSpecialities
            WHERE TrainerID = @TrainerID AND ClassTypesID = @ClassTypesID;
            """;
        return _executor.Exists(sql, ("@TrainerID", trainerId), ("@ClassTypesID", classTypesId));
    }

    // Закрепляет тип занятия за тренером, если связка ещё отсутствует
    public void AddSpeciality(int trainerId, int classTypesId)
    {
        if (!HasSpeciality(trainerId, classTypesId))
        {
            Post(new TrainerSpeciality { TrainerID = trainerId, ClassTypesID = classTypesId });
        }
    }

    // Удаляет квалификацию у тренера по указанному типу занятия
    public void RemoveSpeciality(int trainerId, int classTypesId)
    {
        const string sql = """
            DELETE FROM TrainerSpecialities
            WHERE TrainerID = @TrainerID AND ClassTypesID = @ClassTypesID;
            """;
        _executor.ExecuteNonQuery(sql, ("@TrainerID", trainerId), ("@ClassTypesID", classTypesId));
    }
}

