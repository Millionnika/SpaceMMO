using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal static class InternetEndpoint
{
    private const string KeyName = "SpaceMMO.Dev70.HTTPS";

    internal static void CreateSession()
    {
        using var key = CngKey.Open(KeyName);
        using var rsa = new RSACng(key);
        var request = new CertificateRequest("CN=space.local", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("space.local");
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddMonths(3));
        Console.WriteLine(cert.GetCertHashString(HashAlgorithmName.SHA256));
        Console.WriteLine(cert.ExportCertificatePem());
        using var rootKey = RSA.Create(2048);
        var rootRequest = new CertificateRequest("CN=SpaceMMO Root",rootKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true,false,0,true));
        rootRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign,true));
        using var root = rootRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2),DateTimeOffset.UtcNow.AddYears(1));
        using var serverKey = RSA.Create(2048);
        var gameRequest = new CertificateRequest("CN=space.local",serverKey,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        gameRequest.CertificateExtensions.Add(names.Build());
        using var game = gameRequest.Create(root,DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddMonths(3),RandomNumberGenerator.GetBytes(16));
        Console.WriteLine(root.ExportCertificatePem());
        Console.WriteLine(game.ExportCertificatePem());
        Console.WriteLine(serverKey.ExportRSAPrivateKeyPem());
    }

    internal static void Configure(WebApplicationBuilder builder)
    {
        string? address = Environment.GetEnvironmentVariable("SPACE_INTERNET_IP");
        if (string.IsNullOrEmpty(address)) return;
        string pem = Environment.GetEnvironmentVariable("SPACE_HTTPS_PEM")!;
        using var session = X509Certificate2.CreateFromPem(pem);
        using var key = CngKey.Open(KeyName);
        using var rsa = new RSACng(key);
        var cert = session.CopyWithPrivateKey(rsa);
        builder.WebHost.ConfigureKestrel(options => {
            options.Listen(IPAddress.Loopback,5087);
            options.Listen(IPAddress.Parse(address),8443,listen => listen.UseHttps(cert));
        });
    }
}
