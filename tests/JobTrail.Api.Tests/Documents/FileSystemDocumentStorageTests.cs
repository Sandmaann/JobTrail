using JobTrail.Api.Tests.Infrastructure;
using JobTrail.Application.Documents;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Api.Tests.Documents;

public sealed class FileSystemDocumentStorageTests : IAsyncLifetime
{
    private readonly TempDataDirectory _data = new();
    private ApiFactory _factory = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private IDocumentStorage Storage => _factory.Services.GetRequiredService<IDocumentStorage>();

    public ValueTask InitializeAsync()
    {
        _factory = new ApiFactory(_data.Path);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        _data.Dispose();
    }

    [Fact]
    public async Task Saves_with_size_and_checksum_and_reads_back()
    {
        using var content = new MemoryStream("hello"u8.ToArray());

        var saved = await Storage.SaveAsync("Bewerbungen/Muster GmbH", "a.txt", content, Ct);

        Assert.Equal(new SavedFile("Bewerbungen/Muster GmbH/a.txt", 5, "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824"), saved);
        await using var read = Storage.OpenRead(saved.StoredPath);
        using var reader = new StreamReader(read);
        Assert.Equal("hello", await reader.ReadToEndAsync(Ct));
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(_data.Path, "documents", "Bewerbungen", "Muster GmbH"), "*.tmp"));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("Stammdokumente/../../outside.txt")]
    public void Paths_outside_the_folder_are_refused(string path) =>
        Assert.Throws<ArgumentException>(() => Storage.OpenRead(path));

    [Fact]
    public async Task Folders_outside_are_refused_when_saving()
    {
        using var content = new MemoryStream([1]);

        await Assert.ThrowsAsync<ArgumentException>(() => Storage.SaveAsync("..", "x.txt", content, Ct));
    }

    [Fact]
    public void Deleting_a_missing_file_is_fine() => Storage.Delete("Stammdokumente/missing.pdf");
}
