namespace MessageQueue.Models;

public class QueueDefinition
{
    public string Name { get; internal set; }

    public QueueType QueueType { get; internal set; }
}