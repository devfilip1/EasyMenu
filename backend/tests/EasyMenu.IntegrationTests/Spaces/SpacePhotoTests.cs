using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using EasyMenu.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace EasyMenu.IntegrationTests.Spaces;

/// <summary>
/// PUT/DELETE /api/spaces/{id}/photo (002 research R6): same rules as the menu item photo — JPEG/PNG/WebP by magic
/// bytes, 5 MB max (413 <c>image_too_large</c> also above the endpoint limit), stored under Storage:ImagesPath.
/// </summary>
public sealed partial class SpacePhotoTests(EasyMenuApiFactory factory) : IntegrationTestBase(factory)
{
    private const int MegaByte = 1024 * 1024;

    private static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

    private static byte[] Image(byte[] header, int size = 2048)
    {
        var bytes = new byte[size];
        header.CopyTo(bytes, 0);
        bytes[^2] = 0xFF;
        bytes[^1] = 0xD9;
        return bytes;
    }

    private static MultipartFormDataContent Form(byte[] content, string fileName, string contentType, string field = "file")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, field, fileName } };
    }

    private static string PhotoRoute(Guid spaceId) => $"/api/spaces/{spaceId}/photo";

    private string DiskPath(string photoUrl)
    {
        photoUrl.Should().StartWith("/media/");
        return Path.Combine([Factory.ImagesPath, .. photoUrl["/media/".Length..].Split('/')]);
    }

    private async Task<(RegisteredOwner Owner, SpaceDto Space, HttpClient Client)> ArrangeAsync()
    {
        var owner = await Api.RegisterOwnerAsync();
        return (owner, await Api.CreateSpaceAsync(owner.Token), Api.CreateClient(owner.Token));
    }

    private static async Task<SpaceDto> UploadAsync(HttpClient client, Guid spaceId, byte[] content, string fileName, string contentType) =>
        await ApiDriver.ReadSuccessAsync<SpaceDto>(await client.PutAsync(PhotoRoute(spaceId), Form(content, fileName, contentType)), "upload photo");

    private static async Task<SpaceDto> GetAsync(HttpClient client, Guid spaceId) =>
        await ApiDriver.ReadSuccessAsync<SpaceDto>(await client.GetAsync($"/api/spaces/{spaceId}"), "get space");

    private static async Task AssertProblemAsync(HttpResponseMessage response, int status, string code)
    {
        var problem = await ApiDriver.ReadProblemAsync(response);
        problem.Status.Should().Be(status, problem.RawBody);
        problem.MediaType.Should().Be("application/problem+json");
        problem.Code.Should().Be(code);
    }

    [GeneratedRegex(@"^/media/(?<establishment>[0-9a-fA-F-]{36})/[^/]+\.jpg$")]
    private static partial Regex JpegPhotoUrl();

    [Fact]
    public async Task Jpeg_upload_returns_200_with_photo_url_that_is_served()
    {
        var (owner, space, client) = await ArrangeAsync();
        var jpeg = Image(JpegHeader);

        var response = await client.PutAsync(PhotoRoute(space.Id), Form(jpeg, "camarote.jpg", "image/jpeg"));

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var updated = await ApiDriver.ReadSuccessAsync<SpaceDto>(response, "upload");
        updated.Should().BeEquivalentTo(space with { PhotoUrl = updated.PhotoUrl });
        updated.PhotoUrl.Should().MatchRegex(JpegPhotoUrl());
        JpegPhotoUrl().Match(updated.PhotoUrl!).Groups["establishment"].Value.Should().Be(owner.EstablishmentId.ToString());
        File.Exists(DiskPath(updated.PhotoUrl!)).Should().BeTrue();

        var photo = await Client.GetAsync(updated.PhotoUrl);
        photo.StatusCode.Should().Be(HttpStatusCode.OK);
        photo.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        (await photo.Content.ReadAsByteArrayAsync()).Should().Equal(jpeg);
        (await GetAsync(client, space.Id)).PhotoUrl.Should().Be(updated.PhotoUrl);
    }

    [Fact]
    public async Task New_upload_replaces_the_photo_and_deletes_the_old_file()
    {
        var (_, space, client) = await ArrangeAsync();
        var first = await UploadAsync(client, space.Id, Image(JpegHeader), "a.jpg", "image/jpeg");

        var second = await UploadAsync(client, space.Id, Image(PngHeader), "b.png", "image/png");

        second.PhotoUrl.Should().NotBeNull().And.NotBe(first.PhotoUrl).And.EndWith(".png");
        File.Exists(DiskPath(second.PhotoUrl!)).Should().BeTrue();
        File.Exists(DiskPath(first.PhotoUrl!)).Should().BeFalse("the replaced photo is removed from disk");
    }

    [Fact]
    public async Task File_between_five_and_six_megabytes_returns_413_image_too_large()
    {
        var (_, space, client) = await ArrangeAsync();

        await AssertProblemAsync(await client.PutAsync(PhotoRoute(space.Id),
            Form(Image(JpegHeader, (int)(5.5 * MegaByte)), "big.jpg", "image/jpeg")), 413, "image_too_large");
        (await GetAsync(client, space.Id)).PhotoUrl.Should().BeNull();
    }

    [Fact]
    public async Task Body_above_the_endpoint_limit_returns_413_image_too_large()
    {
        var (_, space, client) = await ArrangeAsync();

        await AssertProblemAsync(await client.PutAsync(PhotoRoute(space.Id),
            Form(Image(JpegHeader, 7 * MegaByte), "huge.jpg", "image/jpeg")), 413, "image_too_large");
    }

    [Fact]
    public async Task Text_disguised_as_png_returns_400_invalid_image_type()
    {
        var (_, space, client) = await ArrangeAsync();

        await AssertProblemAsync(await client.PutAsync(PhotoRoute(space.Id),
            Form("isto é texto"u8.ToArray(), "foto.png", "image/png")), 400, "invalid_image_type");
        (await GetAsync(client, space.Id)).PhotoUrl.Should().BeNull();
    }

    [Fact]
    public async Task Missing_file_returns_400_validation_failed()
    {
        var (_, space, client) = await ArrangeAsync();

        await AssertProblemAsync(await client.PutAsync(PhotoRoute(space.Id),
            Form(Image(JpegHeader), "foto.jpg", "image/jpeg", field: "outro")), 400, "validation_failed");
    }

    [Fact]
    public async Task Delete_photo_returns_204_clears_photo_url_and_deletes_the_file()
    {
        var (_, space, client) = await ArrangeAsync();
        var uploaded = await UploadAsync(client, space.Id, Image(JpegHeader), "a.jpg", "image/jpeg");

        var response = await client.DeleteAsync(PhotoRoute(space.Id));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await GetAsync(client, space.Id)).PhotoUrl.Should().BeNull();
        File.Exists(DiskPath(uploaded.PhotoUrl!)).Should().BeFalse();
    }

    [Fact]
    public async Task Kitchen_gets_403_forbidden()
    {
        var (owner, space, _) = await ArrangeAsync();
        var kitchen = Api.CreateClient(await Api.CreateKitchenTokenAsync(owner.EstablishmentId));

        await AssertProblemAsync(await kitchen.PutAsync(PhotoRoute(space.Id), Form(Image(JpegHeader), "a.jpg", "image/jpeg")), 403, "forbidden");
        await AssertProblemAsync(await kitchen.DeleteAsync(PhotoRoute(space.Id)), 403, "forbidden");
    }

    [Fact]
    public async Task Anonymous_gets_401()
    {
        var (_, space, _) = await ArrangeAsync();

        (await Client.PutAsync(PhotoRoute(space.Id), Form(Image(JpegHeader), "a.jpg", "image/jpeg"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Client.DeleteAsync(PhotoRoute(space.Id))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Isolation_upload_on_a_space_of_a_with_token_of_b_returns_404()
    {
        var (_, spaceA, clientA) = await ArrangeAsync();
        var ownerB = await Api.RegisterOwnerAsync();

        await AssertProblemAsync(await Api.CreateClient(ownerB.Token).PutAsync(PhotoRoute(spaceA.Id),
            Form(Image(JpegHeader), "a.jpg", "image/jpeg")), 404, "not_found");
        (await GetAsync(clientA, spaceA.Id)).PhotoUrl.Should().BeNull();
    }

    [Fact]
    public async Task Isolation_delete_photo_of_a_with_token_of_b_returns_404_and_keeps_the_file()
    {
        var (_, spaceA, clientA) = await ArrangeAsync();
        var uploaded = await UploadAsync(clientA, spaceA.Id, Image(JpegHeader), "a.jpg", "image/jpeg");
        var ownerB = await Api.RegisterOwnerAsync();

        await AssertProblemAsync(await Api.CreateClient(ownerB.Token).DeleteAsync(PhotoRoute(spaceA.Id)), 404, "not_found");
        File.Exists(DiskPath(uploaded.PhotoUrl!)).Should().BeTrue();
    }
}
