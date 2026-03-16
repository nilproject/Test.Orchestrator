namespace MessageQueue.Models;

public enum QueueType
{
    Unknown = 0,
    LongLivingCompetingConsumers = 1,
    EphemeralBroadcast = 2,
}
