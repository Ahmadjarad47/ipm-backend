namespace Ipm.Api.Endpoints.Projects.Documents;

/// <summary>Spec 16 R6: the body of create and update. No type takes the default one.</summary>
public sealed record DocumentRequest(string Title, Guid? TypeId, string? Body);
