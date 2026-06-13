namespace ABox.Client.Ui.Contracts;

/// <summary>
/// Local wire DTO mirroring the server's <c>ABox.Features.Projects.Contracts.ProjectDto</c>
/// (<c>GET /projects</c> → <c>[{ id, name }]</c>). Kept isolated in this one file so a
/// published <c>ABox.Projects.Contracts</c> package/DLL can replace it later with a single
/// reference swap — the rest of the UI binds to this shape only.
/// </summary>
public sealed record ProjectDto(Guid Id, string Name);
