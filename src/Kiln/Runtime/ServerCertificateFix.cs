#if !NET6_0_OR_GREATER
using System;
using System.Net;
using System.Net.Security;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;

namespace Kiln.Runtime;

/// <summary>
/// Makes HTTPS usable from Unity's old Mono. Out of the box it offers servers nothing newer than
/// TLS 1.0 and ships no root certificates, so almost every modern host is rejected - which mods that
/// check for updates or download data find out the hard way.
/// </summary>
internal static class ServerCertificateFix
{
    // The 3.5 profile predates these members of SecurityProtocolType, but the runtime accepts the values.
    private const SecurityProtocolType Tls11 = (SecurityProtocolType)768;
    private const SecurityProtocolType Tls12 = (SecurityProtocolType)3072;

    internal static void Install()
    {
        const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Static;
        var manager = typeof(ServicePointManager);

        // Written straight to the backing fields: on some Unity builds the public setters reject
        // values the profile does not know about.
        manager.GetField("expectContinue", hidden)?.SetValue(null, true);
        manager.GetField("_securityProtocol", hidden)?.SetValue(null,
            SecurityProtocolType.Ssl3 | SecurityProtocolType.Tls | Tls11 | Tls12);

        ServicePointManager.ServerCertificateValidationCallback += Validate;
    }

    /// <summary>
    /// With an empty trust store every chain arrives marked as faulty. Rather than waving everything
    /// through, rebuild the chain with full online checking and accept the server only if that holds up.
    /// </summary>
    private static bool Validate(object sender, X509Certificate certificate, X509Chain chain, SslPolicyErrors errors)
    {
        if (errors == SslPolicyErrors.None)
            return true;

        foreach (var status in chain.ChainStatus)
        {
            // Not knowing whether a certificate was revoked is normal when there is no store to ask.
            if (status.Status == X509ChainStatusFlags.RevocationStatusUnknown)
                continue;

            chain.ChainPolicy.RevocationFlag = X509RevocationFlag.EntireChain;
            chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
            chain.ChainPolicy.UrlRetrievalTimeout = TimeSpan.FromMinutes(1);
            chain.ChainPolicy.VerificationFlags = X509VerificationFlags.AllFlags;

            if (!chain.Build((X509Certificate2)certificate))
                return false;
        }

        return true;
    }
}
#endif
