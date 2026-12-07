using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Abstractions.Storage;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Queries.GetFileLink;

/// <summary>R10: a temporary signed link that downloads the file as an attachment.</summary>
public sealed record GetFileLinkQuery(Guid FileId) : IQuery<DownloadLink>;
