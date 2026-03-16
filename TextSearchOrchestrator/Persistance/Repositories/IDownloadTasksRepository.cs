using Orchestrator.Persistance.DbModels;

namespace Orchestrator.Persistance.Repositories
{
    public interface IDownloadTasksRepository
    {
        Task<(TaskId Id, TaskState State)> Add(string source, bool forReindex, CancellationToken cancellationToken);

        Task AddTaskToTaskGroupLink(TasksGroupId groupId, TaskId taskId, CancellationToken cancellationToken);

        Task UpdateState(TaskId taskId, TaskState downloadingState, CancellationToken cancellationToken);

        IAsyncEnumerable<TasksGroupId> ListGroups(TaskId taskId, CancellationToken cancellationToken);
    }
}