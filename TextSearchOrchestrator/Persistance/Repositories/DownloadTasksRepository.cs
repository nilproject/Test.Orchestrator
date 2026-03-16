using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Orchestrator.Persistance.DbModels;

namespace Orchestrator.Persistance.Repositories;

public class DownloadTasksRepository(DbDataSource dbDataSource) : IDownloadTasksRepository
{
    public async Task AddTaskToTaskGroupLink(
        TasksGroupId groupId,
        TaskId taskId,
        CancellationToken cancellationToken)
    {
        var commandText = """
            insert into tasks_groups_links(tasks_group_id, task_id)
            values (:tasks_group_id, :task_id)
            on conflict do nothing;
            """;

        using var connection = await dbDataSource.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = commandText;

        var prm = command.CreateParameter();
        prm.ParameterName = "tasks_group_id";
        prm.Value = groupId.Id;
        command.Parameters.Add(prm);

        prm = command.CreateParameter();
        prm.ParameterName = "task_id";
        prm.Value = taskId.Id;
        command.Parameters.Add(prm);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<(TaskId Id, TaskState State)> Add(
        string source,
        bool forReindex,
        CancellationToken cancellationToken)
    {
        var commandText = """
            insert into tasks (source)
            values (:source)
            on conflict(source) do
            """;

        if (forReindex)
        {
            commandText += " update set state = 'created'";
        }
        else
        {
            // some magic trick
            commandText += " update set state = state";
        }

        commandText += " returning id, state;";

        using var connection = await dbDataSource.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = commandText;
        var prm = command.CreateParameter();
        prm.ParameterName = "source";
        prm.Value = source;
        command.Parameters.Add(prm);

        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);

        return (
            new(reader.GetInt32(0)),
            Enum.Parse<TaskState>(reader.GetString(1).Split('_')[1], true));
    }

    public async Task UpdateState(TaskId taskId, TaskState downloadingState, CancellationToken cancellationToken)
    {
        var commandText = """
            update tasks
            set state = :state
            where id = :id
            """;

        using var connection = await dbDataSource.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = commandText;

        var prm = command.CreateParameter();
        prm.ParameterName = "id";
        prm.Value = taskId.Id;
        command.Parameters.Add(prm);

        prm = command.CreateParameter();
        prm.ParameterName = "state";
        prm.Value = ((int)downloadingState).ToString("00_") + downloadingState.ToString().ToLowerInvariant();
        command.Parameters.Add(prm);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async IAsyncEnumerable<TasksGroupId> ListGroups(TaskId taskId, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        const string commandText = """
            select tasks_group_id
            from tasks_groups_links
            where task_id = :task_id
            """;

        using var connection = await dbDataSource.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = commandText;

        var prm = command.CreateParameter();
        prm.ParameterName = "task_id";
        prm.Value = taskId.Id;
        command.Parameters.Add(prm);

        using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            yield return new(reader.GetInt32(0));
        }
    }
}
