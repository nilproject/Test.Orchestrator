namespace Contracts;

public static class QueueNames
{
    public const string DownloadTasks = "DownloadTasks";
    public const string DocumentDownloadComplete = "DocumentDownloadComplete";
    public const string DocumentFound = "DocumentFound";
    public const string IndexTasks = "IndexTasks";
    public const string DocumentIndexed = "DocumentIndexed";
    public const string TaskGroupCompleted = "TaskGroupCompleted";

    public const string TaskGroupCompletedEphemeral = "TaskGroupCompleted_{0}";
    public const string DocumentIndexedEphemeral = "DocumentIndexed_{0}";
}
