using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Ipm.IntegrationTests.Infrastructure;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;
using static Ipm.IntegrationTests.Work.WorkApi;

namespace Ipm.IntegrationTests.Foundation;

/// <summary>Dates stay Gregorian whatever culture the server runs under; ar-SA (UmAlQura calendar) is the one that gives a slip away.</summary>
[Collection(ApiCollection.Name)]
public sealed class CultureInvarianceTests(ApiFactory factory)
{
    private const string From = "2070-01-01";
    private const string To = "2070-01-05";

    [Fact]
    public async Task Under_an_ar_SA_culture_the_dates_in_reports_exports_and_notifications_stay_Gregorian()
    {
        var arabic = new CultureInfo("ar-SA", useUserOverride: false);
        Assert.IsType<UmAlQuraCalendar>(arabic.DateTimeFormat.Calendar);

        // Scoped to this test's execution context, which the clients below carry into the requests they send.
        CultureInfo.CurrentCulture = arabic;
        CultureInfo.CurrentUICulture = arabic;
        HttpClient admin, khaled, noura;
        factory.Server.PreserveExecutionContext = true;
        try
        {
            admin = await factory.AdminClientAsync();
            khaled = await factory.SignedInClientAsync("khaled", ApiFactory.DemoPassword);
            noura = await factory.SignedInClientAsync("noura", ApiFactory.DemoPassword);
        }
        finally
        {
            factory.Server.PreserveExecutionContext = false;
        }

        using (admin)
        using (khaled)
        using (noura)
        {
            var (project, _) = await NewProjectAsync(admin);
            await CreateAsync(admin, project);

            var report = await admin.GetAsync(new Uri($"/api/v1/reports/work?from={Day(-2)}&to={Day(2)}&projectIds={project}", UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, report.StatusCode);
            Assert.Equal(
                $"report-{Day(-2, "yyyyMMdd")}-{Day(2, "yyyyMMdd")}.xlsx",
                report.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
            using var book = new XLWorkbook(new MemoryStream(await report.Content.ReadAsByteArrayAsync()));
            var summary = book.Worksheet("الملخص");
            Assert.Equal($"{Day(-2)}  ←  {Day(2)}", summary.Cell(2, 2).GetString());
            Assert.Contains(summary.Cell(4, 2).GetString(), new[] { Day(-1), Day(0), Day(1) });

            // A year the UmAlQura calendar cannot represent is still an ordinary (empty) Gregorian period.
            var longAgo = await admin.GetAsync(new Uri($"/api/v1/reports/work?from=1448-01-01&to=1448-01-31&projectIds={project}", UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, longAgo.StatusCode);

            var export = await admin.GetAsync(new Uri($"/api/v1/audit/export?projectId={project}", UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, export.StatusCode);
            Assert.StartsWith($"audit-{DateTime.UtcNow.Year}", export.Content.Headers.ContentDisposition?.FileName?.Trim('"'), StringComparison.Ordinal);

            var created = await khaled.PostAsJsonAsync(
                new Uri("/api/v1/delegations", UriKind.Relative),
                new { toUserId = await UserIdAsync(admin, "noura"), from = From, to = To, reason = "إجازة" });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var delegationId = (await ReadAsync(created)).GetProperty("id").GetGuid();

            var inbox = (await GetAsync(noura, "/api/v1/notifications?pageSize=100")).Body.GetProperty("items").EnumerateArray();
            Assert.Contains(inbox, n => n.GetProperty("body").GetString()!.EndsWith($"{From} ← {To}", StringComparison.Ordinal));

            Assert.Equal(HttpStatusCode.NoContent, (await khaled.DeleteAsync(new Uri($"/api/v1/delegations/{delegationId}", UriKind.Relative))).StatusCode);
        }
    }

    /// <summary>A day around today in the organization time zone (Riyadh).</summary>
    private static string Day(int offset, string format = "yyyy-MM-dd") =>
        DateTime.UtcNow.AddHours(3).AddDays(offset).ToString(format, CultureInfo.InvariantCulture);
}
