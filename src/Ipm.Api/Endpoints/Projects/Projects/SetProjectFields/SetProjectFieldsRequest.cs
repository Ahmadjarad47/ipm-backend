using System.Text.Json;

namespace Ipm.Api.Endpoints.Projects.Projects.SetProjectFields;

public sealed record SetProjectFieldsRequest(IReadOnlyDictionary<string, JsonElement>? Fields);
