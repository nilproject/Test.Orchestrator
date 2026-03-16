using System.Data.Common;
using Orchestrator.Persistance.DbModels;

namespace Orchestrator.Persistance.Migrations;

public interface IMigration
{
    Task Up(CancellationToken cancellationToken);
}

public class Migration_01_Init(DbDataSource dbDataSource) : IMigration
{
    /*
     * Нет нужды делать полноценные миграции с записью версии в базу.
     * Один скрипт для инициализации только в демострационных целях.
     */
    public async Task Up(CancellationToken cancellationToken)
    {
        var statuses = string.Join(',', Enum.GetValues<TaskState>().Select(static x => "'" + ((int)x).ToString("00_") + x.ToString().ToLowerInvariant() + "'"));
        var defaultStatus = ((int)TaskState.Created).ToString("00_") + TaskState.Created.ToString().ToLowerInvariant();

        var connection = await dbDataSource.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            create table tasks (
                id integer primary key,
                source text,
                state text check(state in ({statuses})) default '{defaultStatus}',
                created text default (datetime('now'))
            );

            create unique index ix_tasks_source
                on tasks (source);

            create table tasks_group (
                id integer primary key,
                state text check(state in ({statuses})) default '{defaultStatus}'
            );

            create table tasks_groups_links (
                tasks_group_id integer,
                task_id integer,

                constraint fk_tasks_group_id
                    foreign key (tasks_group_id)
                    references tasks_group(id),
                
                constraint fk_task_id
                    foreign key (task_id)
                    references tasks(id)
            );

            create unique index ix_tasks_groups_links
                on tasks_groups_links (tasks_group_id, task_id);

            create index ix_tasks_groups_links_by_task_ids
                on tasks_groups_links (task_id);
            """;

        var result = await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
