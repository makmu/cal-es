namespace AgentBase;

public abstract class AgentSettingsBase
{
    public string ConnectionString { get; set; } = null!;
    public string DatabaseName { get; set; } = null!;
}