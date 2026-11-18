using System.Net.Http.Json;
using System.Text.Json;
using SmartFix.Application.Common.Models;
using SmartFix.Domain.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;

namespace SmartFix.IntegrationTests;

public static class TestData
{
    public static byte[] Jpeg(int w = 64, int h = 64)
    {
        using var image = new Image<Rgb24>(w, h, new Rgb24(200, 120, 40));
        using var ms = new MemoryStream();
        image.Save(ms, new JpegEncoder());
        return ms.ToArray();
    }

    public static ByteArrayContent File(byte[] bytes, string contentType)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        return content;
    }

    /// <summary>Looks up the catalog + locations through the public API (ids are assigned by the seeder).</summary>
    public static async Task<(int ServiceId, int GovernorateId, int AreaId)> PlumbingInKhususAsync(ApiClient client, string serviceNameEn = "Water leak repair")
    {
        var catalog = await client.GetJsonAsync<JsonElement>("/api/catalog/services");
        int serviceId = 0;
        foreach (var cat in catalog.EnumerateArray())
            foreach (var s in cat.GetProperty("services").EnumerateArray())
                if (s.GetProperty("nameEn").GetString() == serviceNameEn) serviceId = s.GetProperty("id").GetInt32();
        var govs = await client.GetJsonAsync<JsonElement>("/api/catalog/governorates");
        var qly = govs.EnumerateArray().First(g => g.GetProperty("code").GetString() == "QLY").GetProperty("id").GetInt32();
        var areas = await client.GetJsonAsync<JsonElement>($"/api/catalog/governorates/{qly}/areas");
        var area = areas.EnumerateArray().First(a => a.GetProperty("nameEn").GetString() == "Al Khusus").GetProperty("id").GetInt32();
        return (serviceId, qly, area);
    }

    private static readonly object SlotLock = new();
    private static DateTime _nextSlotLocal = DateTime.MinValue;

    /// <summary>
    /// Every request in the suite gets its own valid 15-minute slot (Cairo time, 08:00–23:00, from tomorrow on) so the
    /// server-side schedule rules and the per-customer / per-technician conflict checks never collide between tests.
    /// </summary>
    public static DateTime NextSlotUtc()
    {
        lock (SlotLock)
        {
            if (_nextSlotLocal == DateTime.MinValue)
                _nextSlotLocal = CairoTime.NowLocal().Date.AddDays(1).AddHours(9);
            var slot = _nextSlotLocal;
            _nextSlotLocal = slot.AddMinutes(SchedulingRules.SlotMinutes);
            if (_nextSlotLocal.TimeOfDay >= SchedulingRules.DayEnd.Subtract(TimeSpan.FromMinutes(SchedulingRules.SlotMinutes)))
                _nextSlotLocal = _nextSlotLocal.Date.AddDays(1) + SchedulingRules.DayStart;
            return CairoTime.ToUtc(slot);
        }
    }

    public static MultipartFormDataContent RequestForm(int serviceId, int govId, int areaId, int images = 1, bool urgent = false, decimal quantity = 1, byte[]? imageBytes = null, string imageName = "photo.jpg")
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(serviceId.ToString()), "serviceId" },
            { new StringContent("The kitchen sink pipe is leaking under the cabinet and water is pooling."), "description" },
            { new StringContent(govId.ToString()), "governorateId" },
            { new StringContent(areaId.ToString()), "areaId" },
            { new StringContent("12 Test Street, Al Khusus"), "address" },
            { new StringContent("30.1286"), "latitude" },
            { new StringContent("31.3025"), "longitude" },
            { new StringContent(NextSlotUtc().ToString("o")), "preferredDate" },
            { new StringContent(urgent ? "true" : "false"), "isUrgent" },
            { new StringContent(quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)), "quantity" }
        };
        for (var i = 0; i < images; i++)
            form.Add(File(imageBytes ?? Jpeg(), "image/jpeg"), "images", imageName);
        return form;
    }

    public static async Task<int> CreateRequestAsync(ApiClient customer, string? idempotencyKey = null, bool urgent = false, decimal quantity = 1, string serviceNameEn = "Water leak repair")
    {
        var (serviceId, gov, area) = await PlumbingInKhususAsync(customer, serviceNameEn);
        var response = await customer.PostFormAsync("/api/requests", RequestForm(serviceId, gov, area, 1, urgent, quantity), idempotencyKey ?? Guid.NewGuid().ToString());
        await response.ShouldBeAsync(201);
        return (await response.JsonAsync()).GetProperty("id").GetInt32();
    }

    public static async Task<int> CreateBookingAsync(ApiClient customer, int requestId, int technicianId, string? key = null)
    {
        var response = await customer.PostJsonAsync("/api/bookings", new { serviceRequestId = requestId, technicianId }, key ?? Guid.NewGuid().ToString());
        await response.ShouldBeAsync(201);
        return (await response.JsonAsync()).GetProperty("id").GetInt32();
    }

    public static async Task<int> DemoTechnicianIdAsync(ApiClient technician)
    {
        var me = await technician.GetJsonAsync<JsonElement>("/api/auth/me");
        return me.GetProperty("id").GetInt32();
    }

    public static async Task UploadPhotosAsync(ApiClient technician, int bookingId, string type)
    {
        var form = new MultipartFormDataContent { { File(Jpeg(), "image/jpeg"), "photos", $"{type.ToLower()}.jpg" } };
        var response = await technician.PostFormAsync($"/api/bookings/{bookingId}/photos?type={type}", form);
        await response.ShouldBeAsync(200);
    }

    public static async Task<JsonElement> SetStatusAsync(ApiClient technician, int bookingId, string status, int expected = 200, string? code = null)
    {
        var response = await technician.PostJsonAsync($"/api/bookings/{bookingId}/status", new { status });
        await response.ShouldBeAsync(expected, code);
        return await response.JsonAsync();
    }

    /// <summary>Drives a booking from REQUESTED to COMPLETED the legitimate way (photos included).</summary>
    public static async Task CompleteBookingAsync(ApiClient technician, int bookingId)
    {
        (await technician.PostJsonAsync($"/api/bookings/{bookingId}/accept", null)).EnsureSuccessStatusCode();
        await SetStatusAsync(technician, bookingId, "ON_THE_WAY");
        await SetStatusAsync(technician, bookingId, "ARRIVED");
        await UploadPhotosAsync(technician, bookingId, "BEFORE");
        await SetStatusAsync(technician, bookingId, "IN_PROGRESS");
        await UploadPhotosAsync(technician, bookingId, "AFTER");
        // Default method is cash: the technician must confirm the receipt before completion is allowed.
        await ConfirmCashAsync(technician, bookingId);
        await SetStatusAsync(technician, bookingId, "COMPLETED");
    }

    public static async Task<JsonElement> ConfirmCashAsync(ApiClient technician, int bookingId, int expected = 200, string? code = null)
    {
        var response = await technician.PostJsonAsync($"/api/bookings/{bookingId}/payment/cash-received", null, Guid.NewGuid().ToString());
        await response.ShouldBeAsync(expected, code);
        return await response.JsonAsync();
    }

    public static MultipartFormDataContent ProofForm(string reference, string? note = null)
    {
        var form = new MultipartFormDataContent { { File(Jpeg(), "image/jpeg"), "proof", "receipt.jpg" }, { new StringContent(reference), "transferReference" } };
        if (note is not null) form.Add(new StringContent(note), "note");
        return form;
    }

    public static MultipartFormDataContent SettlementForm(decimal amount, string method, string reference, bool withReceipt = true, string? note = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(amount.ToString(System.Globalization.CultureInfo.InvariantCulture)), "amount" },
            { new StringContent(method), "method" },
            { new StringContent(reference), "transferReference" }
        };
        if (withReceipt) form.Add(File(Jpeg(), "image/jpeg"), "receipt", "receipt.jpg");
        if (note is not null) form.Add(new StringContent(note), "note");
        return form;
    }
}
