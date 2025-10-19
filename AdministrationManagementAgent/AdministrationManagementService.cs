using MongoDB.Driver;

namespace AdministrationManagementAgent;

public class AdministrationManagementService
{
    private readonly IMongoCollection<Organization> _organizations;

    public AdministrationManagementService(AdministrationManagementAgentSettings settings)
    {
        var client = new MongoClient(settings.ConnectionString);
        var database = client.GetDatabase(settings.DatabaseName);
        _organizations = database.GetCollection<Organization>("Organizations");
    }

    public Task<List<Organization>> GetOrganizationsAsync()
    {
        return _organizations.Find(organization => true).ToListAsync();
    }
}