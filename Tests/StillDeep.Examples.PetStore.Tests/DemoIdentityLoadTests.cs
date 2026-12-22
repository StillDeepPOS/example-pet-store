using StillDeep.Pos.Lib;
using StillDeep.Shared.SecretStore;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Real path of a demo post against the obfuscated packages: pos.json carries demo_mode: true and no post (each machine draws
/// and keeps its own), the connection values come from the portable encrypted demo identity file (fixed key), and
/// LoadSettings applies them.
/// </summary>
public sealed class DemoIdentityLoadTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "petstore-demo-load-" + Guid.NewGuid().ToString("N"));
    private const string DemoPostsPathEnvVar = "STILLDEEP_DEMO_POSTS_PATH";

    private readonly string? _previousDemo = Environment.GetEnvironmentVariable(DemoIdentityFile.PathEnvVar);
    private readonly string? _previousDemoPosts = Environment.GetEnvironmentVariable(DemoPostsPathEnvVar);

    public DemoIdentityLoadTests()
    {
        Directory.CreateDirectory(_folder);
        Environment.SetEnvironmentVariable(DemoIdentityFile.PathEnvVar, Path.Combine(_folder, DemoIdentityFile.FileName));
        Environment.SetEnvironmentVariable(DemoPostsPathEnvVar, Path.Combine(_folder, "demo-posts"));
    }

    [Fact]
    public void A_reduced_pos_json_takes_its_connection_from_the_portable_demo_identity()
    {
        Guid postId = Guid.Parse("019a0000-0000-7000-8000-00000000c001");
        WriteIdentity();
        string posJson = Path.Combine(_folder, "pos.json");
        File.WriteAllText(posJson, """
            {
              "post_id": "019a0000-0000-7000-8000-00000000c001",
              "post_label": "Caisse boutique",
              "demo_mode": true
            }
            """);

        PosSettings settings = PosApplication.LoadSettings(posJson);

        Assert.Equal(postId.ToString("D"), settings.PostId);
        Assert.Equal("https://grpc-petstore.stilldeeppos.com:50063", settings.ServerAddress);
        Assert.Equal("stilldeep123", settings.DemoPassword);
        Assert.Equal("https://petstore.stilldeeppos.com/bureau/", settings.WakeUrl);
        Assert.Equal("Caisse boutique", settings.PostLabel);
        Assert.Null(settings.Identity);
    }

    [Fact]
    public void The_shipped_pos_json_draws_this_machines_own_post_once_and_keeps_it()
    {
        WriteIdentity();
        string posJson = Path.Combine(_folder, "pos.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "pos.json"), posJson);

        PosSettings first = PosApplication.LoadSettings(posJson);
        PosSettings again = PosApplication.LoadSettings(posJson);

        Assert.True(Guid.TryParseExact(first.PostId, "D", out Guid drawn) && drawn != Guid.Empty, first.PostId);
        Assert.NotEqual("019a0000-0000-7000-8000-00000000c001", first.PostId);
        Assert.Equal(first.PostId, again.PostId);
        Assert.Equal("https://grpc-petstore.stilldeeppos.com:50063", first.ServerAddress);
    }

    [Fact]
    public void A_demo_post_without_its_portable_identity_refuses_to_start()
    {
        string posJson = Path.Combine(_folder, "pos.json");
        File.WriteAllText(posJson, """{ "demo_mode": true }""");

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => PosApplication.LoadSettings(posJson));

        Assert.Contains(DemoIdentityFile.FileName, refused.Message, StringComparison.Ordinal);
    }

    private static void WriteIdentity()
        => File.WriteAllBytes(DemoIdentityFile.Resolve(), DemoIdentityFile.Seal(new DemoIdentity
        {
            ServerAddress = "https://grpc-petstore.stilldeeppos.com:50063",
            DemoPassword = "stilldeep123",
            WakeUrl = "https://petstore.stilldeeppos.com/bureau/",
        }));

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(DemoIdentityFile.PathEnvVar, _previousDemo);
        Environment.SetEnvironmentVariable(DemoPostsPathEnvVar, _previousDemoPosts);
        Directory.Delete(_folder, recursive: true);
    }
}
