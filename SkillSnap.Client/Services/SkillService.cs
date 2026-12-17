
using System.Net.Http.Json;
using SkillSnap.Client.Models;

namespace SkillSnap.Client.Services;

public class SkillService
{
    private readonly HttpClient _httpClient;

    public SkillService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<Skill>> GetSkillsAsync()
    {
        return await _httpClient.GetFromJsonAsync<List<Skill>>(
            "api/skills") ?? new List<Skill>();
    }

    public async Task AddSkillAsync(Skill newSkill)
    {
        var response = await _httpClient.PostAsJsonAsync(
            "api/skills", newSkill);

        response.EnsureSuccessStatusCode();
    }

    public async Task UpdateSkillAsync(int id, Skill updatedSkill)
    {
        var response = await _httpClient.PutAsJsonAsync(
            $"api/skills/{id}", updatedSkill);

        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteSkillAsync(int id)
    {
        var response = await _httpClient.DeleteAsync(
            $"api/skills/{id}");

        response.EnsureSuccessStatusCode();
    }
}
