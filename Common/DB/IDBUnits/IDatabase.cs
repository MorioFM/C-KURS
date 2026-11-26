namespace MyAPP.Common.DB.IDBUnits;

public interface IDatabase : IDisposable
{
    IClassType ClassTypes { get; }
    IClient Clients { get; }
    IGroupMembers GroupMembers { get; }
    IRoom Rooms { get; }
    IRoomClassCompatibility RoomClassCompatibilities { get; }
    IStudyGroup StudyGroups { get; }
    ISсhedule Schedules { get; }
    ITrainer Trainers { get; }
    ITrainerSpeciality TrainerSpecialities { get; }

    // Проверка доступности подключения к базе данных
    bool TestConnection();

    // Инициализация схемы и таблиц базы данных
    void Initialize();

    // Остановка активных операций и освобождение ресурсов
    void Release();
}
