using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using SwiboStyle.Ssg.Forms;

namespace SwiboStyle.Ssg.Tests;

public class FormModelTests
{
    [Fact]
    public void ReadsFieldsIntoPropertiesWithoutRegardToCase()
    {
        var model = Form(("name", "Aoi"), ("seats", "3"), ("newsletter", "on"), ("day", "2026-01-02")).Bind<Booking>();

        Assert.True(model.IsValid);
        Assert.Equal("Aoi", model.Value.Name);
        Assert.Equal(3, model.Value.Seats);
        Assert.True(model.Value.Newsletter);
        Assert.Equal(new DateOnly(2026, 1, 2), model.Value.Day);
    }

    [Fact]
    public void ReportsWhatTheValidationAttributesSay()
    {
        var model = Form(("name", " "), ("seats", "9")).Bind<Booking>();

        Assert.False(model.IsValid);
        Assert.Equal("Tell us your name.", model.ErrorFor(nameof(Booking.Name)));
        Assert.Equal("The field Number of seats must be between 1 and 4.", model.ErrorFor(nameof(Booking.Seats)));
        Assert.Null(model.ErrorFor(nameof(Booking.Day)));
    }

    [Fact]
    public void ReportsAFieldThatIsNotOfThePropertyType()
    {
        var model = Form(("name", "Aoi"), ("seats", "three")).Bind<Booking>();

        Assert.Equal("The value of Number of seats is not valid.", model.ErrorFor(nameof(Booking.Seats)));
        Assert.Equal(1, model.Value.Seats);
    }

    [Fact]
    public void LeavesAPropertyWithoutFieldAsItWasCreated()
    {
        var model = Form(("name", "Aoi")).Bind<Booking>();

        Assert.True(model.IsValid);
        Assert.Equal(1, model.Value.Seats);
        Assert.Null(model.Value.Day);
    }

    [Fact]
    public void RefusesAnAttributeThatNeedsTheWholeObject()
        => Assert.Throws<InvalidOperationException>(() => Form(("password", "a"), ("again", "a")).Bind<Passwords>());

    [Fact]
    public async Task MapsAHandlerClassAtItsRouteAttribute()
    {
        var router = new OnDemandRouter().MapHandler<BookingHandler>();
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(router, renderer);

        Assert.Equal(["/booking/*/"], router.Routes.Select(route => route.ToWildcard()));
        Assert.Equal(["/booking/*/"], router.FormRoutes.Select(route => route.ToWildcard()));

        var shown = module.Render(JsonSerializer.SerializeToUtf8Bytes(new { id = 1, path = "/booking/hall/", now = "2026-01-02T03:04:05Z" }));
        Assert.Equal("""{"status":200,"contentType":"text/plain; charset=utf-8","body":"hall"}""", Encoding.UTF8.GetString(shown.Body));

        var refused = module.Submit(Submission(2, "/booking/hall/", ("name", "")));
        Assert.Equal("""{"status":400,"contentType":"text/plain; charset=utf-8","body":"Tell us your name."}""", Encoding.UTF8.GetString(refused.Body));

        var asked = module.Submit(Submission(3, "/booking/hall/", ("name", "Aoi")));
        Assert.Equal(OnDemandStatus.HostCallWanted, asked.Status);
        var accepted = module.Resume(JsonSerializer.SerializeToUtf8Bytes(new { id = 3, result = new { outcome = "completed" } }));
        Assert.Equal("""{"status":302,"location":"/booking/hall/done/"}""", Encoding.UTF8.GetString(accepted.Body));
    }

    [Fact]
    public void RefusesAHandlerClassWithoutRouteOrMethods()
    {
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapHandler<Booking>());
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapHandler<EmptyHandler>());
    }

    private static FormFields Form(params (string Name, string Value)[] fields)
        => new(fields.Select(field => new KeyValuePair<string, string>(field.Name, field.Value)));

    private static byte[] Submission(long id, string path, params (string Name, string Value)[] fields)
        => JsonSerializer.SerializeToUtf8Bytes(new
        {
            id,
            path,
            now = "2026-01-02T03:04:05Z",
            fields = fields.Select(field => new[] { field.Name, field.Value }),
        });
}

public sealed class Booking
{
    [Required(ErrorMessage = "Tell us your name.")]
    public string Name { get; set; } = "";

    [Range(1, 4)]
    [Display(Name = "Number of seats")]
    public int Seats { get; set; } = 1;

    public bool Newsletter { get; set; }

    public DateOnly? Day { get; set; }
}

public sealed class Passwords
{
    public string Password { get; set; } = "";

    [Compare(nameof(Password))]
    public string Again { get; set; } = "";
}

[Route("/booking/{room}/")]
public sealed class BookingHandler
{
    public static IResult OnGet(string room) => Results.Text(room);

    public async Task<IResult> OnPostAsync(string room, FormFields form, HostCalls host)
    {
        var booking = form.Bind<Booking>();
        if (!booking.IsValid)
        {
            return Results.Text(booking.Errors.Values.First(), statusCode: 400);
        }

        await host.RememberAsync(room, booking.Value.Name, TimeSpan.FromMinutes(1));
        return Results.Redirect($"/booking/{room}/done/");
    }
}

[Route("/empty/")]
public sealed class EmptyHandler;
