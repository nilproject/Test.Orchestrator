namespace Orchestrator.Persistance.DbModels;

public enum TaskState
{
    Unknown = 0,
    Failed = 1,
    Created = 2,
    DownloadStarted = 3,
    Downloaded = 4,
    IndexStarted = 5,
    Done = 6,
}
