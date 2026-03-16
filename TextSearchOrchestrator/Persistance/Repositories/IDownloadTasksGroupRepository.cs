using Orchestrator.Persistance.DbModels;

namespace Orchestrator.Persistance.Repositories
{
    public interface IDownloadTasksGroupRepository
    {
        Task<TasksGroupId> AddTaskGroup(CancellationToken cancellationToken);
        
        Task<TaskState?> GetState(TasksGroupId groupId, CancellationToken cancellationToken);

        IAsyncEnumerable<TaskId>  ListChildren(TasksGroupId taskGroupId, CancellationToken cancellationToken);

        Task<TaskState> UpdateState(TasksGroupId tasksGroupId, CancellationToken cancellationToken);
    }
}