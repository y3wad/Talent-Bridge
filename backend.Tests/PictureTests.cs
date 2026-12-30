using System.Buffers.Binary;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using backend.Auth;
using backend.Data;
using backend.Models;
using backend.Organizations;
using backend.Pictures;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace backend.Tests;

/// <summary>
/// Profile photos and backgrounds (D124): what may be uploaded and what is made of it, who gets to see a photo and where,
/// the limit on uploads, what an Admin can do, and that old files go.
/// </summary>
public class PictureTests(ApiFactory api) : ApiTest(api)
{
    private const string Mine = "/api/account/pictures";

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        foreach (var file in Directory.GetFiles(Api.PicturesRoot))
            File.Delete(file); // of the tests before
    }

    // ---------- pictures to upload ----------

    /// <summary>The left half red, the right half blue.</summary>
    private static byte[] Image(int width = 600, int height = 400, SKEncodedImageFormat format = SKEncodedImageFormat.Jpeg)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        surface.Canvas.Clear(SKColors.Blue);
        surface.Canvas.DrawRect(0, 0, width / 2f, height, new SKPaint { Color = SKColors.Red });
        using var image = surface.Snapshot();
        return image.Encode(format, 95).ToArray();
    }

    /// <summary>A JPEG as a phone makes it: held upright (the sensor's picture must be turned), with a place written into it.</summary>
    private static byte[] FromPhone(ushort orientation, string place)
    {
        var note = Encoding.ASCII.GetBytes(place + "\0");
        var tiff = new List<byte>();
        void Short(int value) { var b = new byte[2]; BinaryPrimitives.WriteUInt16BigEndian(b, (ushort)value); tiff.AddRange(b); }
        void Long(int value) { var b = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(b, value); tiff.AddRange(b); }
        tiff.AddRange("MM"u8.ToArray()); Short(42); Long(8);
        Short(3);
        Short(0x010E); Short(2); Long(note.Length); Long(8 + 2 + 3 * 12 + 4);  // the description
        Short(0x0112); Short(3); Long(1); Short(orientation); Short(0);
        Short(0x8825); Short(4); Long(1); Long(8 + 2 + 3 * 12 + 4);            // where the location would be
        Long(0);
        tiff.AddRange(note);
        var exif = "Exif\0\0"u8.ToArray().Concat(tiff).ToArray();
        var length = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)(exif.Length + 2));
        var jpeg = Image(400, 200);
        return [.. jpeg[..2], 0xFF, 0xE1, .. length, .. exif, .. jpeg[2..]];
    }

    /// <summary>A PNG of a few bytes that says it is as large as given.</summary>
    internal static byte[] PngThatSays(int width, int height)
    {
        static byte[] Chunk(string type, byte[] data)
        {
            var body = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            var (length, crc) = (new byte[4], new byte[4]);
            BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
            var sum = 0xFFFFFFFFu;
            foreach (var b in body)
            {
                sum ^= b;
                for (var i = 0; i < 8; i++)
                    sum = (sum & 1) != 0 ? (sum >> 1) ^ 0xEDB88320u : sum >> 1;
            }
            BinaryPrimitives.WriteUInt32BigEndian(crc, ~sum);
            return [.. length, .. body, .. crc];
        }
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        (header[8], header[9]) = (8, 2);
        using var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.Fastest, leaveOpen: true))
            zip.Write(new byte[100]);
        return [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Chunk("IHDR", header), .. Chunk("IDAT", packed.ToArray()), .. Chunk("IEND", [])];
    }

    // ---------- requests ----------

    private Task<Answer> Upload(Session who, byte[] picture, string kind = "Photo", string name = "me.jpg")
    {
        var file = new ByteArrayContent(picture);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg"); // what is claimed does not count
        return Put($"{Mine}/{kind}", new MultipartFormDataContent { { file, "Picture", name } }, who);
    }

    private async Task<string> UploadOk(Session who, string kind = "Photo", byte[]? picture = null)
    {
        Reset(who);
        var answer = await Upload(who, picture ?? Image(), kind);
        Expect(answer, 200);
        return answer[kind == "Photo" ? "photo" : "background"].GetString()!;
    }

    private async Task<(int Code, byte[] Content, HttpResponseMessage Response)> Read(string ticket, Session? who, string size = "Small")
    {
        using var client = Api.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/pictures/{ticket}?size={size}");
        if (who is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", who.AccessToken);
        var response = await client.SendAsync(request);
        return ((int)response.StatusCode, await response.Content.ReadAsByteArrayAsync(), response);
    }

    private static string NameOf(string ticket) => ticket.Split('.')[0];
    private string[] FilesOf(string ticket) => Directory.GetFiles(Api.PicturesRoot, NameOf(ticket) + "*");

    private async Task<Session> NewStudent(string? name = null)
    {
        var (uni, domain) = await CreatePartnerUniversity();
        return await RegisterStudent(uni, domain, name);
    }

    // ---------- what is stored ----------

    [Theory]
    [InlineData("Photo", "Small", 96, 96)]
    [InlineData("Photo", "Large", 320, 320)]
    [InlineData("Background", "Small", 480, 120)]
    [InlineData("Background", "Large", 1600, 400)]
    public async Task Every_format_becomes_a_WebP_image_of_a_fixed_size(string kind, string size, int width, int height)
    {
        var student = await NewStudent();
        foreach (var format in new[] { SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp })
        {
            var (code, content, response) = await Read(await UploadOk(student, kind, Image(format: format)), student, size);
            Assert.Equal(200, code);
            Assert.Equal("image/webp", response.Content.Headers.ContentType!.MediaType);
            Assert.True(response.Headers.CacheControl!.NoStore);
            using var made = SKBitmap.Decode(content);
            using var codec = SKCodec.Create(new MemoryStream(content));
            Assert.Equal((SKEncodedImageFormat.Webp, width, height), (codec.EncodedFormat, made.Width, made.Height));
            // The middle is kept: red on the left, blue on the right.
            Assert.True(made.GetPixel(2, height / 2) is { Red: > 200, Blue: < 60 } && made.GetPixel(width - 3, height / 2) is { Red: < 60, Blue: > 200 });
        }
    }

    [Theory]
    [InlineData(1, true, false)]  // as it is: red on the left
    [InlineData(3, true, true)]   // upside down
    [InlineData(6, false, false)] // a phone held upright: the left side of the sensor is the top
    [InlineData(8, false, true)]
    public async Task A_photo_is_turned_upright_and_its_location_and_the_file_itself_are_not_kept(ushort orientation, bool leftToRight, bool blueFirst)
    {
        var student = await NewStudent();
        var upload = FromPhone(orientation, "31.9539N 35.9106E Amman");
        var ticket = await UploadOk(student, picture: upload);

        var files = FilesOf(ticket);
        Assert.Equal(2, files.Length); // the two sizes, not the upload
        Assert.All(files, file =>
        {
            var text = Encoding.Latin1.GetString(File.ReadAllBytes(file));
            foreach (var trace in new[] { "Amman", "31.9539", "Exif", "EXIF", "ICCP", "XMP" })
                Assert.DoesNotContain(trace, text);
        });
        using var made = SKBitmap.Decode((await Read(ticket, student, "Large")).Content);
        var (first, last) = leftToRight ? (made.GetPixel(10, 160), made.GetPixel(309, 160)) : (made.GetPixel(160, 10), made.GetPixel(160, 309));
        if (blueFirst)
            (first, last) = (last, first);
        Assert.True(first is { Red: > 200, Blue: < 60 } && last is { Red: < 60, Blue: > 200 }, $"{first} {last}");
    }

    [Fact]
    public async Task Transparent_parts_become_white()
    {
        var student = await NewStudent();
        using var bitmap = new SKBitmap(200, 200);
        bitmap.Erase(SKColors.Transparent);
        var ticket = await UploadOk(student, picture: bitmap.Encode(SKEncodedImageFormat.Png, 100).ToArray());
        using var made = SKBitmap.Decode((await Read(ticket, student)).Content);
        Assert.True(made.GetPixel(5, 5) is { Red: > 250, Green: > 250, Blue: > 250, Alpha: 255 });
    }

    [Fact]
    public async Task Anything_else_is_refused_by_its_content()
    {
        var student = await NewStudent();
        var jpeg = Image();
        var refused = new (byte[] Content, string Why)[]
        {
            ("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray(), PictureConverter.NotAPicture),
            ("GIF89a"u8.ToArray().Concat(new byte[200]).ToArray(), PictureConverter.NotAPicture),
            ("<html><script>alert(1)</script></html>"u8.ToArray(), PictureConverter.NotAPicture),
            ([], PictureConverter.NotAPicture),
            ([0xFF, 0xD8, 0xFF, 0xE0, .. new byte[300]], PictureConverter.Unreadable),
            (jpeg[..(jpeg.Length / 2)], PictureConverter.Unreadable),
            (Image(95, 300), PictureConverter.TooSmall),
            (PngThatSays(10_001, 100), PictureConverter.TooManyPixels),
            (PngThatSays(9_000, 9_000), PictureConverter.TooManyPixels),
        };
        foreach (var (content, why) in refused)
        {
            Reset(student);
            var answer = await Upload(student, content);
            Expect(answer, 400);
            Assert.Contains(why, answer.Text);
        }
        Reset(student);
        var tooLarge = await Upload(student, [.. jpeg, .. new byte[PictureLimits.MaxBytes]]);
        Expect(tooLarge, 400, "at most 5 MB");
        Expect(await Put($"{Mine}/Photo", new MultipartFormDataContent { { new StringContent("x"), "Other" } }, student), 400);
        Expect(await Upload(student, jpeg, "Logo"), 400);
        Assert.Empty(Directory.GetFiles(Api.PicturesRoot));
        Assert.Equal(JsonValueKind.Null, (await Get(Mine, student))["photo"].ValueKind);
    }

    /// <summary>The addresses are the same in every test, and the limit counts on from one test to the next.</summary>
    private void Reset(Session who) => Api.Services.GetRequiredService<PictureUploadLimiter>().Forget(who.Email);

    // ---------- replace, remove, clean up ----------

    [Fact]
    public async Task A_replaced_or_removed_picture_is_gone_with_its_files()
    {
        var student = await NewStudent();
        var (first, background) = (await UploadOk(student), await UploadOk(student, "Background"));
        var second = await UploadOk(student);
        Assert.NotEqual(NameOf(first), NameOf(second));
        Assert.Empty(FilesOf(first));
        Assert.Equal(404, (await Read(first, student)).Code);
        Assert.Equal(200, (await Read(second, student)).Code);

        var left = await Delete($"{Mine}/Photo", student);
        Expect(left, 200);
        Assert.Equal((JsonValueKind.Null, NameOf(background)), (left["photo"].ValueKind, NameOf(left["background"].GetString()!)));
        Assert.Empty(FilesOf(second));
        Assert.Equal(404, (await Read(second, student)).Code);
        Expect(await Delete($"{Mine}/Photo", student), 200); // once more is fine
        Expect(await Delete($"{Mine}/Background", student), 200);
        Assert.Empty(FilesOf(background));
    }

    [Fact]
    public async Task Two_uploads_at_the_same_time_leave_one_picture()
    {
        var student = await NewStudent();
        Reset(student);
        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Upload(student, Image())));
        Assert.All(answers, a => Expect(a, 200));
        var last = (await Get(Mine, student))["photo"].GetString()!;
        Assert.Equal(200, (await Read(last, student)).Code);
        foreach (var other in answers.Select(a => a["photo"].GetString()!).Where(t => NameOf(t) != NameOf(last)))
            Assert.Empty(FilesOf(other));
        await using var db = Api.CreateDb();
        Assert.Equal(1, await db.AccountPictures.CountAsync(p => p.AccountEmail == student.Email));
    }

    [Fact]
    public async Task The_clean_up_deletes_only_files_that_no_picture_uses()
    {
        var student = await NewStudent();
        var ticket = await UploadOk(student);
        var unused = new string('a', 32);
        foreach (var name in new[] { unused + "-small.webp", unused + "-large.webp", "notes.txt" })
            File.WriteAllBytes(Path.Combine(Api.PicturesRoot, name), [1]);
        await using var scope = Api.Services.CreateAsyncScope();
        var pictures = scope.ServiceProvider.GetRequiredService<PictureService>();
        await pictures.DeleteUnusedFilesAsync(TimeSpan.FromHours(1), default); // too young: an upload may be about to name them
        Assert.True(File.Exists(Path.Combine(Api.PicturesRoot, unused + "-small.webp")));

        await pictures.DeleteUnusedFilesAsync(TimeSpan.FromSeconds(-5), default);
        Assert.False(File.Exists(Path.Combine(Api.PicturesRoot, unused + "-small.webp")));
        Assert.True(File.Exists(Path.Combine(Api.PicturesRoot, "notes.txt")));
        Assert.Equal(200, (await Read(ticket, student)).Code);
    }

    // ---------- who sees it ----------

    [Fact]
    public async Task A_ticket_works_only_for_the_account_it_was_given_to_and_ends()
    {
        var (owner, other) = (await NewStudent(), await NewStudent());
        var ticket = await UploadOk(owner);
        Assert.Equal(200, (await Read(ticket, owner)).Code);
        Assert.Equal(404, (await Read(ticket, other)).Code);
        Assert.Equal(404, (await Read(ticket, await Admin())).Code);
        Assert.Equal(401, (await Read(ticket, null)).Code);
        foreach (var made in new[] { NameOf(ticket), NameOf(ticket) + ".9999999.x", ticket + "x", ticket.Replace('.', ':'), "..%2f..%2fsecret", new string('a', 500) })
            Assert.Equal(404, (await Read(made, owner)).Code);

        var clock = new ManualClock(new DateTimeOffset(2026, 12, 30, 10, 59, 0, TimeSpan.Zero));
        var tickets = new PictureTickets(Options.Create(new JwtOptions { SigningKey = ApiFactory.SigningKey }), clock);
        var given = tickets.Create("a@x.test", "name");
        clock.Advance(TimeSpan.FromMinutes(60));
        Assert.Equal("name", tickets.Read("A@x.test ", given));
        Assert.Null(tickets.Read("b@x.test", given));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Null(tickets.Read("a@x.test", given));
    }

    [Fact]
    public async Task The_photo_is_in_every_answer_that_shows_the_person_to_somebody()
    {
        var admin = await Admin();
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var evaluator = await AddEvaluator(company);
        var (uni, domain) = await CreatePartnerUniversity();
        var lead = await AddRepresentative(uni, isLead: true);
        var (leader, member, invited, stranger) = (await RegisterStudent(uni, domain), await RegisterStudent(uni, domain), await RegisterStudent(uni, domain), await RegisterStudent(uni, domain));
        foreach (var person in new[] { rep, evaluator, lead, leader, member, invited, admin })
            await UploadOk(person);
        var team = await CreateTeam(leader, await CreateOpenChallenge(rep), member);
        Expect(await Post($"/api/teams/{team}/invitations", new { email = invited.Email }, leader), 201);
        Expect(await Post($"/api/teams/{team}/invitations", new { email = stranger.Email }, leader), 201);

        async Task Sees(Session viewer, JsonElement person, string field = "photo")
        {
            var ticket = person.GetProperty(field).GetString();
            Assert.True(ticket is not null, person.ToString());
            Assert.Equal(200, (await Read(ticket, viewer)).Code);
        }
        async Task<JsonElement> Of(string url, Session viewer)
        {
            var answer = await Get(url, viewer);
            Expect(answer, 200);
            return answer.Json;
        }
        static JsonElement One(JsonElement list, string email, string field = "email") =>
            list.EnumerateArray().Single(p => p.GetProperty(field).GetString() == email);

        // Teams and invitations: the leader sees the members and those invited, the invited student sees the leader.
        var shown = await Of($"/api/teams/{team}", leader);
        await Sees(leader, One(shown.GetProperty("members"), member.Email));
        await Sees(leader, One(shown.GetProperty("pendingInvitations"), invited.Email, "studentEmail"), "studentPhoto");
        Assert.Equal(JsonValueKind.Null, One(shown.GetProperty("pendingInvitations"), stranger.Email, "studentEmail").GetProperty("studentPhoto").ValueKind); // has none
        var invitation = (await Of("/api/invitations", invited)).EnumerateArray().Single();
        await Sees(invited, invitation, "leaderPhoto");
        Assert.False(invitation.TryGetProperty("leaderEmail", out _)); // the address was not shown before, and is not now

        // The people pages and the lists of students and accounts.
        var organization = await Of($"/api/organizations/{company}", rep);
        await Sees(rep, One(organization.GetProperty("representatives"), rep.Email));
        await Sees(rep, One(organization.GetProperty("evaluators"), evaluator.Email));
        await Sees(lead, One(await Of($"/api/universities/{uni}/students", lead), member.Email));
        var account = One((await Of("/api/admin/accounts?pageSize=50", admin)).GetProperty("items"), member.Email);
        await Sees(admin, account);
        Assert.True(account.GetProperty("hasPictures").GetBoolean());
        await Sees(admin, One(await Of("/api/admin/staff", admin), admin.Email));

        // A request to represent the university.
        Expect(await Post($"/api/teams/{team}/representation", null, leader), 200);
        await Sees(lead, One((await Of($"/api/representation-requests", lead)).EnumerateArray().Single().GetProperty("members"), leader.Email));

        // The support chat, both ways.
        var thread = await Post("/api/support/threads", new { subject = "S", body = "B" }, rep);
        Expect(thread, 201);
        var id = thread["thread"].GetProperty("id").GetInt32();
        await Sees(admin, (await Of($"/api/support/threads/{id}", admin)).GetProperty("messages").EnumerateArray().Single());
        Expect(await Post($"/api/support/threads/{id}/messages", new { body = "Answer" }, admin), 201);
        await Sees(rep, One((await Of($"/api/support/threads/{id}", rep)).GetProperty("messages"), admin.Email, "senderEmail"));
    }

    [Fact]
    public async Task A_solution_shows_no_photos_to_those_who_judge_it()
    {
        var company = await CreateCompany();
        var (rep, evaluator) = (await AddRepresentative(company), await AddEvaluator(company));
        var student = await NewStudent();
        await UploadOk(student);
        var challenge = await CreateOpenChallenge(rep);
        var solution = await Submit(student, challenge, await CreateTeam(student, challenge));
        await EndByDeadline(challenge);
        foreach (var judge in new[] { rep, evaluator })
            foreach (var url in new[] { $"/api/submissions/{solution}", $"/api/challenges/{challenge}/submissions" })
            {
                var answer = await Get(url, judge);
                Expect(answer, 200);
                Assert.Contains(student.Email, answer.Text);
                Assert.DoesNotContain("photo", answer.Text, StringComparison.OrdinalIgnoreCase);
            }
    }

    /// <summary>No answer shows an evaluator a student with a photo today; should one ever, the photo stays out.</summary>
    [Fact]
    public async Task An_evaluator_never_gets_a_students_photo()
    {
        var student = await NewStudent();
        var evaluator = await AddEvaluator(await CreateCompany());
        await UploadOk(student);
        await UploadOk(evaluator);
        await using var scope = Api.Services.CreateAsyncScope();
        async Task<List<string?>> Shown(string role)
        {
            List<StudentRef> people = [new(student.Email, "Student"), new(evaluator.Email, "Evaluator")];
            var context = new ActionContext(new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new(AuthClaims.Email, "viewer@x.test"), new(AuthClaims.Role, role)], "test", AuthClaims.Email, AuthClaims.Role))
            }, new RouteData(), new ActionDescriptor());
            var filter = new ShownPhotos(scope.ServiceProvider.GetRequiredService<AppDbContext>(), scope.ServiceProvider.GetRequiredService<PictureTickets>());
            var result = new ResultExecutingContext(context, [], new OkObjectResult(people), new object());
            await filter.OnResultExecutionAsync(result, () => Task.FromResult(new ResultExecutedContext(context, [], result.Result, new object())));
            return people.Select(p => p.Photo is null ? null : NameOf(p.Photo)).ToList();
        }
        Assert.All(await Shown(Roles.Representative), Assert.NotNull);
        Assert.Equal([true, false], (await Shown(Roles.Evaluator)).Select(photo => photo is null));
    }

    /// <summary>A photo that an answer holds deeper inside is only filled when every type on the way passes it on.</summary>
    [Fact]
    public void Every_answer_that_holds_people_with_photos_passes_them_on()
    {
        static IEnumerable<Type> Inside(Type type) => type.GetProperties()
            .Select(p => p.PropertyType).Select(t => t.IsGenericType && t.GetGenericArguments().Length == 1 ? t.GetGenericArguments()[0] : t);
        var types = typeof(IShowsPhotos).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && t.Name.EndsWith("Response", StringComparison.Ordinal)).ToList();
        Assert.True(types.Count(t => typeof(IShowsPhotos).IsAssignableFrom(t)) >= 10);
        Assert.Empty(types.Where(t => !typeof(IShowsPhotos).IsAssignableFrom(t) && Inside(t).Any(i => typeof(IShowsPhotos).IsAssignableFrom(i))));
    }

    // ---------- limits and Admins ----------

    [Fact]
    public async Task Ten_uploads_an_hour_for_each_account_refused_ones_included()
    {
        var (student, other) = (await NewStudent(), await NewStudent());
        Reset(student);
        Reset(other);
        for (var i = 0; i < 10; i++)
            Expect(await Upload(student, i % 2 == 0 ? Image() : "no picture"u8.ToArray()), i % 2 == 0 ? 200 : 400);
        var refused = await Upload(student, Image());
        Expect(refused, 429, "Too many pictures uploaded. Try again in 60 minutes.");
        Expect(await Upload(other, Image()), 200);
        Expect(await Delete($"{Mine}/Photo", student), 200); // removing is always possible
    }

    [Fact]
    public async Task An_Admin_sees_and_removes_both_pictures_and_the_owner_is_told()
    {
        var (admin, student) = (await Admin(), await NewStudent());
        await UploadOk(student);
        await UploadOk(student, "Background");
        var url = $"/api/admin/accounts/{student.Email}/pictures";
        var shown = await Get(url, admin);
        Expect(shown, 200);
        foreach (var kind in new[] { "photo", "background" })
            Assert.Equal(200, (await Read(shown[kind].GetString()!, admin, "Large")).Code);

        Expect(await Get(url, student), 403);
        Expect(await Delete(url + "/Photo", student), 403);
        Expect(await Get("/api/admin/accounts/nobody@x.test/pictures", admin), 404);
        Expect(await Delete("/api/admin/accounts/nobody@x.test/pictures/Photo", admin), 404);

        Assert.Equal(JsonValueKind.Null, (await Delete(url + "/Photo", admin))["photo"].ValueKind);
        Expect(await Delete(url + "/Background", admin), 200);
        Expect(await Delete(url + "/Background", admin), 200); // nothing left: no second notification
        Assert.Empty(FilesOf(shown["photo"].GetString()!));
        var kinds = (await Get("/api/notifications", student))["items"].EnumerateArray().Select(n => n.GetProperty("kind").GetString()).ToList();
        Assert.Equal(["BackgroundRemoved", "PhotoRemoved"], kinds);
    }

    [Fact]
    public async Task Every_role_can_have_both_pictures()
    {
        var company = await CreateCompany();
        foreach (var person in new[] { await Admin(), await AddRepresentative(company), await AddEvaluator(company), await NewStudent() })
        {
            Reset(person);
            Expect(await Upload(person, Image()), 200);
            Expect(await Upload(person, Image(), "Background"), 200);
        }
        Expect(await Get(Mine), 401);
        Expect(await Put($"{Mine}/Photo", new MultipartFormDataContent { { new ByteArrayContent(Image()), "Picture", "x.jpg" } }), 401);
    }
}
