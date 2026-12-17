using System.Net.Http.Json;
using SkillSnap.Client.Models;

namespace SkillSnap.Client.Services;

public class ProjectService
{
    private readonly HttpClient _httpClient;

    public ProjectService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<Project>> GetProjectsAsync()
    {
        return await _httpClient.GetFromJsonAsync<List<Project>>(
            "api/projects") ?? new List<Project>();
    }

    public async Task AddProjectAsync(Project newProject)
    {
        var response = await _httpClient.PostAsJsonAsync(
            "api/projects", newProject);

        response.EnsureSuccessStatusCode();
    }

    public async Task UpdateProjectAsync(int id, Project updatedProject)
    {
        var response = await _httpClient.PutAsJsonAsync(
            $"api/projects/{id}", updatedProject);

        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteProjectAsync(int id)
    {
        var response = await _httpClient.DeleteAsync(
            $"api/projects/{id}");

        response.EnsureSuccessStatusCode();
    }
}
