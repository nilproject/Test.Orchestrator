using System.Data.Common;
using System.Runtime.CompilerServices;
using Orchestrator.Persistance.DbModels;

namespace Orchestrator.Persistance.Repositories;

public class DownloadTasksGroupRepository(DbDataSource dbDataSource) : IDownloadTasksGroupRepository
{
    public async Task<TasksGroupId> AddTaskGroup(CancellationToken cancellationToken)
    {
        const string commandText = """
            insert into tasks_group
            default values
            returning id;
            """;

        using var connection = await dbDataSource.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = commandText;

        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);

        return new(reader.GetInt32(0));
    }

    public async Task<TaskState?> GetState(TasksGroupId groupId, CancellationToken cancellationToken)
    {
        const string commandText = """
            select state
            from tasks_group
            where id = :tasks_group_id
            """;

        using var connection = await dbDataSource.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = commandText;

        var prm = command.CreateParameter();
        prm.ParameterName = "tasks_group_id";
        prm.Value = groupId.Id;
        command.Parameters.Add(prm);

        using var reader = await command.ExecuteReaderAsync(cancellationToken);

        if (await reader.ReadAsync(cancellationToken))
            return Enum.Parse<TaskState>(reader.GetString(0).Split('_')[1], true);

        return null;
    }

    public async IAsyncEnumerable<TaskId> ListChildren(TasksGroupId tasksGroupId, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        const string commandText = """
            select task_id
            from tasks_groups_links
            where tasks_group_id = :tasks_group_id
            """;

        using var connection = await dbDataSource.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = commandText;

        var prm = command.CreateParameter();
        prm.ParameterName = "tasks_group_id";
        prm.Value = tasksGroupId.Id;
        command.Parameters.Add(prm);

        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        
        while(await reader.ReadAsync(cancellationToken))
        {
            yield return new(reader.GetInt32(0));
        }
    }

    public async Task<TaskState> UpdateState(TasksGroupId tasksGroupId, CancellationToken cancellationToken)
    {
        var commandText = """
            with children_tasks_min_state as (
                select min(task.state) as state
                from tasks_groups_links, tasks task
                where 
                    tasks_group_id = :tasks_group_id
                    and task.id = task_id
            )
            update tasks_group
            set state = (select state from children_tasks_min_state)
            returning state
            """;

        using var connection = await dbDataSource.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = commandText;
        var prm = command.CreateParameter();
        prm.ParameterName = "tasks_group_id";
        prm.Value = tasksGroupId.Id;
        command.Parameters.Add(prm);

        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);

        return Enum.Parse<TaskState>(reader.GetString(0).Split('_')[1], true);
    }
}
