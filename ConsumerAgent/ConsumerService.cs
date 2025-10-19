using MongoDB.Driver;

namespace ConsumerAgent;

public class ConsumerService
{
    private readonly IMongoCollection<TranslationDocument> _translations;

    public ConsumerService(ConsumerAgentSettings settings)
    {
        var client = new MongoClient(settings.ConnectionString);
        var database = client.GetDatabase(settings.DatabaseName);
        _translations = database.GetCollection<TranslationDocument>("TranslationDocuments");
    }

    public async  Task<Dictionary<string,object>> GetTranslations(string organizationName, string teamName, string projectName, string language)
    {
        return (await _translations.Find(
            Builders<TranslationDocument>.Filter.And(
                Builders<TranslationDocument>.Filter.Eq(x => x.OrganizationName, organizationName),
                Builders<TranslationDocument>.Filter.Eq(x => x.TeamName, teamName),
                Builders<TranslationDocument>.Filter.Eq(x => x.ProjectName, projectName),
                Builders<TranslationDocument>.Filter.Eq(x => x.Language, language)
            )).SingleAsync()).Translations.ToDictionary();
    }
}