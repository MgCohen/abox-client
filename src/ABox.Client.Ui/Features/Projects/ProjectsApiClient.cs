using System.Net.Http.Json;
using ABox.Features.Projects.Contracts;

namespace ABox.Client.Ui.Features.Projects;

/// <summary>
/// Typed client over the ABox server's project endpoints. The <see cref="HttpClient"/>
/// (and its <c>BaseAddress</c>) is supplied per head: the web head reads it from config /
/// <c>HostEnvironment</c>; the MAUI head compiles in a constant. <c>GetFromJsonAsync</c>
/// uses the case-insensitive web defaults, so the server's camelCase <c>id</c>/<c>name</c>
/// bind cleanly to <see cref="ProjectDto"/>.
/// </summary>
public sealed class ProjectsApiClient(HttpClient http)
{
    public Task<ProjectDto[]?> GetProjectsAsync(CancellationToken ct = default) =>
        http.GetFromJsonAsync<ProjectDto[]>("projects", ct);
}
