using System.Data;
using Microsoft.Data.Sqlite;
using MyAPP.Common.DB.Entity;
using MyAPP.Common.DB.IDBUnits;

using MyAPP.Drivers.SQLite;

namespace MyAPP.Drivers.SQLite.Tables;

// Таблица TrainerSpecialities в SQLite: описывает SQL-операции и передаёт их в SqliteExecutor
public class SqliteTrainerSpecialities : ITrainerSpeciality
{
    internal const string CreateSql = """
        CREATE TABLE IF NOT EXISTS TrainerSpecialities (
            TrainerSpecialitiesID INTEGER PRIMARY KEY AUTOINCREMENT,
            TrainerID INTEGER NOT NULL,
            ClassTypesID INTEGER NOT NULL,
            UNIQUE (TrainerID, ClassTypesID),
            FOREIGN KEY (TrainerID) REFERENCES Trainers (TrainerID) ON DELETE CASCADE ON UPDATE CASCADE,
            FOREIGN KEY (ClassTypesID) REFERENCES ClassTypes (ClassTypesID) ON DELETE CASCADE ON UPDATE CASCADE
        );

        CREATE INDEX IF NOT EXISTS idx_trainerspeciality_class ON TrainerSpecialities (ClassTypesID);
        CREATE INDEX IF NOT EXISTS idx_trainerspeciality_trainer ON TrainerSpecialities (TrainerID);
        """;

    private readonly SqliteExecutor<TrainerSpeciality> _executor;

    public int TrainerSpecialitiesID { get; set; }
    public int TrainerID { get; set; }
    public int ClassTypesID { get; set; }

    // Создаёт обработчик таблицы TrainerSpecialities с исполнителем SqliteExecutor<TrainerSpeciality>
    public SqliteTrainerSpecialities(SqliteExecutor<TrainerSpeciality> executor)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    }

    // Преобразует текущую строку SqliteDataReader в объект TrainerSpeciality
    private static TrainerSpeciality Map(SqliteDataReader reader)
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

