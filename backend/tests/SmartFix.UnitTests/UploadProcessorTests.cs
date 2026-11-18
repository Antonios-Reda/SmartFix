using System.Text;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;
using SmartFix.Application.Common.Options;
using SmartFix.Domain.Exceptions;
using SmartFix.Infrastructure.Storage;
using Xunit;

namespace SmartFix.UnitTests;

public sealed class UploadProcessorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "smartfix-tests", Guid.NewGuid().ToString("N"));
    private readonly LocalFileStorage _storage;
    private readonly UploadProcessor _processor;

    public UploadProcessorTests()
    {
        var options = Options.Create(new StorageOptions { RootPath = _root, MaxImageBytes = 5 * 1024 * 1024, MaxDocumentBytes = 10 * 1024 * 1024, MaxImageDimension = 512 });
        _storage = new LocalFileStorage(options);
        _processor = new UploadProcessor(_storage, options);
    }

    private static byte[] JpegWithExif(int width = 64, int height = 64)
    {
        using var image = new Image<Rgb24>(width, height, new Rgb24(10, 120, 140));
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.GPSLatitude, new[] { new Rational(30), new Rational(2), new Rational(39) });
        exif.SetValue(ExifTag.Make, "TestPhone");
        image.Metadata.ExifProfile = exif;
        using var ms = new MemoryStream();
        image.Save(ms, new JpegEncoder());
        return ms.ToArray();
    }

    [Fact]
    public async Task Valid_jpeg_is_reencoded_with_metadata_stripped_and_random_name()
    {
        var bytes = JpegWithExif();
        var result = await _processor.ProcessImageAsync(new MemoryStream(bytes), "../../etc/passwd photo.JPG", bytes.Length, "requests");

        Assert.Equal("image/jpeg", result.ContentType);
        Assert.DoesNotContain("..", result.StoragePath);
        Assert.Matches("^requests/\\d{4}/\\d{2}/[0-9a-f]{32}\\.jpg$", result.StoragePath);
        Assert.Equal("passwd photo.jpg", result.SafeFileName);

        await using var stored = await _storage.OpenReadAsync(result.StoragePath);
        Assert.NotNull(stored);
        using var reloaded = await Image.LoadAsync(stored!);
        Assert.Null(reloaded.Metadata.ExifProfile);
    }

    [Fact]
    public async Task Oversized_image_is_downscaled()
    {
        var bytes = JpegWithExif(1200, 300);
        var result = await _processor.ProcessImageAsync(new MemoryStream(bytes), "wide.jpg", bytes.Length, "requests");
        await using var stored = await _storage.OpenReadAsync(result.StoragePath);
        using var reloaded = await Image.LoadAsync(stored!);
        Assert.Equal(512, reloaded.Width);
        Assert.Equal(128, reloaded.Height);
    }

    [Fact]
    public async Task Extension_spoofing_is_detected_by_magic_bytes()
    {
        var fake = Encoding.ASCII.GetBytes("<?php echo 'owned'; ?>" + new string('A', 100));
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _processor.ProcessImageAsync(new MemoryStream(fake), "shell.png", fake.Length, "requests"));
        Assert.Equal(ErrorCodes.FileInvalid, ex.Code);
    }

    [Fact]
    public async Task Disallowed_extensions_are_rejected_before_reading()
    {
        var bytes = JpegWithExif();
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _processor.ProcessImageAsync(new MemoryStream(bytes), "photo.svg", bytes.Length, "requests"));
        Assert.Equal(ErrorCodes.FileTypeNotAllowed, ex.Code);
        ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _processor.ProcessImageAsync(new MemoryStream(bytes), "photo.exe", bytes.Length, "requests"));
        Assert.Equal(ErrorCodes.FileTypeNotAllowed, ex.Code);
        ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _processor.ProcessImageAsync(new MemoryStream(bytes), "document.pdf", bytes.Length, "requests"));
        Assert.Equal(ErrorCodes.FileTypeNotAllowed, ex.Code); // PDFs are documents, not request images
    }

    [Fact]
    public async Task Files_over_the_limit_are_rejected()
    {
        var bytes = JpegWithExif();
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _processor.ProcessImageAsync(new MemoryStream(bytes), "big.jpg", 6 * 1024 * 1024, "requests"));
        Assert.Equal(ErrorCodes.FileTooLarge, ex.Code);
    }

    [Fact]
    public async Task Truncated_image_is_rejected()
    {
        var bytes = JpegWithExif()[..40];
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _processor.ProcessImageAsync(new MemoryStream(bytes), "broken.jpg", bytes.Length, "requests"));
        Assert.Equal(ErrorCodes.FileInvalid, ex.Code);
    }

    [Fact]
    public async Task Pdf_documents_are_accepted_but_active_content_is_rejected()
    {
        var pdf = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n2 0 obj << /Type /Pages /Kids [] /Count 0 >> endobj\ntrailer << /Root 1 0 R >>\n%%EOF\n");
        var ok = await _processor.ProcessDocumentAsync(new MemoryStream(pdf), "receipt.pdf", pdf.Length, "proofs");
        Assert.Equal("application/pdf", ok.ContentType);
        Assert.EndsWith(".pdf", ok.StoragePath);

        var malicious = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj << /Type /Catalog /OpenAction << /S /JavaScript /JS (app.alert(1)) >> >> endobj\n%%EOF\n");
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _processor.ProcessDocumentAsync(new MemoryStream(malicious), "evil.pdf", malicious.Length, "proofs"));
        Assert.Equal(ErrorCodes.FileInvalid, ex.Code);

        var spoofed = Encoding.ASCII.GetBytes("%PDF-1.4\n%%EOF\n");
        ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _processor.ProcessDocumentAsync(new MemoryStream(spoofed), "proof.jpg", spoofed.Length, "proofs"));
        Assert.Equal(ErrorCodes.FileTypeNotAllowed, ex.Code);
    }

    [Fact]
    public async Task Storage_refuses_path_traversal_on_read()
    {
        Assert.Null(await _storage.OpenReadAsync("../outside.txt"));
        Assert.Null(await _storage.OpenReadAsync("/etc/passwd"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch { /* best effort */ }
    }
}
