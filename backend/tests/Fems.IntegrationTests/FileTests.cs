using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Audit;
using Fems.Domain.Files;
using Fems.Domain.Organization;
using Fems.Domain.Settings;
using Fems.Domain.Vehicles;
using Fems.IntegrationTests.Database;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>Upload and download of vehicle document files and photos (task 2.1).</summary>
[Collection(DatabaseCollection.Name)]
public sealed class FileTests(TestDatabase database, SharedApi shared) : IClassFixture<SharedApi>
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7 a test document"u8];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private sealed record Setup(long BranchId, long VehicleId, long DocumentId)
    {
        public string FileUrl => $"/api/vehicles/{VehicleId}/documents/{DocumentId}/file";

        public string PhotoUrl => $"/api/vehicles/{VehicleId}/photo";
    }

    [Fact]
    public async Task DocumentFile_IsUploadedAndDownloaded_WithItsName()
    {
        var setup = await CreateAsync();
        var client = await SignInAsync();

        (await UploadAsync(client, setup.FileUrl, "../فاتورة.pdf", Pdf)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var response = await client.GetAsync(setup.FileUrl);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync()).Should().Equal(Pdf);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        response.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        response.Content.Headers.ContentDisposition.FileNameStar.Should().Be("فاتورة.pdf");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");

        var documents = await client.GetFromJsonAsync<JsonElement>($"/api/vehicles/{setup.VehicleId}/documents");
        documents[0].GetProperty("fileName").GetString().Should().Be("فاتورة.pdf");
    }

    [Fact]
    public async Task OpeningADocument_IsInTheActivityLog_ButNotThePhoto()
    {
        var setup = await CreateAsync();
        var client = await SignInAsync();
        (await client.GetAsync(setup.FileUrl)).StatusCode.Should().Be(HttpStatusCode.NotFound); // No file yet.
        await UploadAsync(client, setup.FileUrl, "استمارة.pdf", Pdf);
        await UploadAsync(client, setup.PhotoUrl, "car.png", Png);

        (await client.GetAsync(setup.FileUrl)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync(setup.PhotoUrl)).StatusCode.Should().Be(HttpStatusCode.OK);

        await using var db = database.CreateContext();
        var plate = await db.Set<Vehicle>().Where(v => v.Id == setup.VehicleId).Select(v => v.PlateNumber).SingleAsync();
        var row = await db.Set<AuditLog>().OrderByDescending(l => l.Id)
            .FirstAsync(l => l.Action == AuditAction.Opened);
        (row.EntityType, row.EntityId).Should().Be(("VehicleDocument", setup.DocumentId));
        row.EntityName.Should().StartWith($"{plate} · ");
        row.NewValues.Should().Be("{\"FileId\":\"استمارة.pdf\"}");
        row.UserId.Should().NotBeNull();
        (await db.Set<AuditLog>().CountAsync(l => l.Action == AuditAction.Opened && l.EntityId == setup.DocumentId
            && l.EntityType == "VehicleDocument")).Should().Be(1);
    }

    [Fact]
    public async Task File_IsStoredOutsideTheProgram_UnderARandomName()
    {
        var setup = await CreateAsync();
        var client = await SignInAsync();
        var before = StoredOnDisk();

        await UploadAsync(client, setup.FileUrl, "secret-name.pdf", Pdf);

        var added = StoredOnDisk().Except(before).Should().ContainSingle().Subject;
        added.Should().EndWith(".pdf").And.NotContain("secret-name");
        await using var db = database.CreateContext();
        var file = await db.Set<StoredFile>().OrderByDescending(f => f.Id).FirstAsync();
        file.Size.Should().Be(Pdf.Length);
        file.Sha256.Should().HaveLength(64);
        file.CreatedBy.Should().NotBeNull("the log must show who uploaded it");
        // No address leads to the file itself.
        (await client.GetAsync($"/{file.StoragePath}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("virus.pdf", "MZ this is a program", "file_type")]
    [InlineData("page.html", "<script>alert(1)</script>", "file_type")]
    [InlineData("empty.pdf", "", "file_empty")]
    public async Task Upload_OfAWrongFile_IsRefusedAndNothingIsKept(string name, string content, string code)
    {
        var setup = await CreateAsync();
        var client = await SignInAsync();
        var before = StoredOnDisk();

        var response = await UploadAsync(client, setup.FileUrl, name, System.Text.Encoding.UTF8.GetBytes(content));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be(code);
        StoredOnDisk().Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task Upload_LargerThanTheSetting_IsRefused()
    {
        var setup = await CreateAsync();
        var client = await SignInAsync();
        await SetMaxSizeAsync("1");
        try
        {
            var big = new byte[1024 * 1024 + 1];
            Pdf.CopyTo(big, 0);
            var response = await UploadAsync(client, setup.FileUrl, "big.pdf", big);

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
                .Should().Be("file_too_large");
            (await UploadAsync(client, setup.FileUrl, "small.pdf", big[..^1])).StatusCode
                .Should().Be(HttpStatusCode.NoContent);
        }
        finally
        {
            await SetMaxSizeAsync("20");
        }
    }

    [Fact]
    public async Task Photo_MustBeAPicture_AndANewOneReplacesIt()
    {
        var setup = await CreateAsync();
        var client = await SignInAsync();
        (await client.GetAsync(setup.PhotoUrl)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await UploadAsync(client, setup.PhotoUrl, "a.pdf", Pdf)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await UploadAsync(client, setup.PhotoUrl, "a.png", Png)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var first = await PhotoIdAsync(setup.VehicleId);
        (await UploadAsync(client, setup.PhotoUrl, "b.png", Png)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await PhotoIdAsync(setup.VehicleId)).Should().NotBe(first);
        await using var db = database.CreateContext();
        (await db.Set<StoredFile>().AnyAsync(f => f.Id == first)).Should().BeTrue("files are never deleted");
        var log = await db.Set<Fems.Domain.Audit.AuditLog>().Where(a => a.EntityType == "Vehicle" && a.EntityId == setup.VehicleId)
            .OrderByDescending(a => a.Id).Select(a => a.NewValues).FirstAsync();
        log.Should().Contain("b.png");
    }

    [Theory]
    [InlineData(PermissionKeys.VehicleView, false)]
    [InlineData(PermissionKeys.VehicleDocumentsManage, true)]
    public async Task DocumentFile_OnlyTheDocumentManagerUploads(string permission, bool allowed)
    {
        var setup = await CreateAsync();

        var response = await UploadAsync(await SignInAsync(permission), setup.FileUrl, "a.pdf", Pdf);

        response.StatusCode.Should().Be(allowed ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Files_NeedASignedInUserWithinTheScope()
    {
        var setup = await CreateAsync();
        var other = await CreateAsync();
        await UploadAsync(await SignInAsync(), setup.FileUrl, "a.pdf", Pdf);
        await UploadAsync(await SignInAsync(), setup.PhotoUrl, "a.png", Png);

        (await shared.CreateClient().GetAsync(setup.FileUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await UploadAsync(shared.CreateClient(), setup.FileUrl, "a.pdf", Pdf)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);

        var (outsider, _, _) = await shared.SignInWithUserAsync(
            [PermissionKeys.VehicleView, PermissionKeys.VehicleManage, PermissionKeys.VehicleDocumentsManage],
            ScopeType.Branch, other.BranchId, SharedApi.LongAgo);
        (await outsider.GetAsync(setup.FileUrl)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await outsider.GetAsync(setup.PhotoUrl)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await UploadAsync(outsider, setup.FileUrl, "a.pdf", Pdf)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await UploadAsync(outsider, setup.PhotoUrl, "a.png", Png)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        // The document of another vehicle cannot be reached through your own vehicle.
        var mixed = $"/api/vehicles/{other.VehicleId}/documents/{setup.DocumentId}/file";
        (await outsider.GetAsync(mixed)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ReplacedDocument_KeepsItsFile_AndTakesNoNewOne()
    {
        var setup = await CreateAsync();
        var client = await SignInAsync();
        await UploadAsync(client, setup.FileUrl, "old.pdf", Pdf);
        await using (var db = database.CreateContext())
        {
            await db.Set<VehicleDocument>().Where(d => d.Id == setup.DocumentId)
                .ExecuteUpdateAsync(u => u.SetProperty(d => d.IsCurrent, false));
        }

        (await UploadAsync(client, setup.FileUrl, "new.pdf", Pdf)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await client.GetAsync(setup.FileUrl)).Content.Headers.ContentDisposition!.FileName.Should().Be("old.pdf");
    }

    private async Task<HttpClient> SignInAsync(string? permission = null) => (await shared.SignInWithUserAsync(
        permission is null
            ? [PermissionKeys.VehicleView, PermissionKeys.VehicleManage, PermissionKeys.VehicleDocumentsManage]
            : [permission],
        ScopeType.All, null, SharedApi.LongAgo)).Client;

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, string url, string name, byte[] content)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return client.PostAsync(url, new MultipartFormDataContent { { file, "file", name } });
    }

    private string[] StoredOnDisk() =>
        [.. shared.Api.Files.GetFiles("*", SearchOption.AllDirectories).Select(f => f.Name)];

    private async Task SetMaxSizeAsync(string value)
    {
        await using var db = database.CreateContext();
        await db.Set<SystemSetting>().Where(s => s.Key == "Files.MaxSizeMb")
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Value, value));
    }

    private async Task<long?> PhotoIdAsync(long vehicleId)
    {
        await using var db = database.CreateContext();
        return await db.Set<Vehicle>().Where(v => v.Id == vehicleId).Select(v => v.PhotoFileId).SingleAsync();
    }

    private async Task<Setup> CreateAsync()
    {
        await using var db = database.CreateContext();
        var branch = new Branch { Code = SharedApi.NewCode(), Name = "Branch" };
        db.Add(branch);
        await db.SaveChangesAsync();
        var department = new Department { Code = SharedApi.NewCode(), Name = "Department", BranchId = branch.Id };
        db.Add(department);
        await db.SaveChangesAsync();
        var vehicle = new Vehicle
        {
            Brand = "Toyota", Model = "Hilux", Year = 2024, BranchId = branch.Id, DepartmentId = department.Id,
            VehicleTypeId = await db.Set<VehicleType>().Where(t => t.NameEn == "Car").Select(t => t.Id).SingleAsync(),
        };
        vehicle.SetPlate(SharedApi.NewCode());
        db.Add(vehicle);
        await db.SaveChangesAsync();
        var document = new VehicleDocument
        {
            VehicleId = vehicle.Id, Type = VehicleDocumentType.Insurance, ExpiryDate = new DateOnly(2030, 1, 1),
        };
        db.Add(document);
        await db.SaveChangesAsync();
        return new Setup(branch.Id, vehicle.Id, document.Id);
    }
}
