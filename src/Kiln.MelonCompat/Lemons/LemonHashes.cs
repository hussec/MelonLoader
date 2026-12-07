using System.IO;
using System.Security.Cryptography;

namespace MelonLoader.Lemons.Cryptography;

// The hash helpers of the MelonLoader API. They are plain wrappers over the framework's algorithms.

public class LemonMD5
{
    private readonly HashAlgorithm _algorithm = MD5.Create();

    public LemonMD5() { }

    public static byte[] ComputeMD5Hash(byte[] buffer) => new LemonMD5().ComputeHash(buffer);
    public static byte[] ComputeMD5Hash(byte[] buffer, int offset, int count) => new LemonMD5().ComputeHash(buffer, offset, count);
    public static byte[] ComputeMD5Hash(Stream inputStream) => new LemonMD5().ComputeHash(inputStream);

    public byte[] ComputeHash(byte[] buffer) => _algorithm.ComputeHash(buffer);
    public byte[] ComputeHash(byte[] buffer, int offset, int count) => _algorithm.ComputeHash(buffer, offset, count);
    public byte[] ComputeHash(Stream inputStream) => _algorithm.ComputeHash(inputStream);
}

public class LemonSHA256
{
    private readonly HashAlgorithm _algorithm = SHA256.Create();

    public LemonSHA256() { }

    public static byte[] ComputeSHA256Hash(byte[] buffer) => new LemonSHA256().ComputeHash(buffer);
    public static byte[] ComputeSHA256Hash(byte[] buffer, int offset, int count) => new LemonSHA256().ComputeHash(buffer, offset, count);
    public static byte[] ComputeSHA256Hash(Stream inputStream) => new LemonSHA256().ComputeHash(inputStream);

    public byte[] ComputeHash(byte[] buffer) => _algorithm.ComputeHash(buffer);
    public byte[] ComputeHash(byte[] buffer, int offset, int count) => _algorithm.ComputeHash(buffer, offset, count);
    public byte[] ComputeHash(Stream inputStream) => _algorithm.ComputeHash(inputStream);
}

public class LemonSHA512
{
    private readonly HashAlgorithm _algorithm = SHA512.Create();

    public LemonSHA512() { }

    public static byte[] ComputeSHA512Hash(byte[] buffer) => new LemonSHA512().ComputeHash(buffer);
    public static byte[] ComputeSHA512Hash(byte[] buffer, int offset, int count) => new LemonSHA512().ComputeHash(buffer, offset, count);
    public static byte[] ComputeSHA512Hash(Stream inputStream) => new LemonSHA512().ComputeHash(inputStream);

    public byte[] ComputeHash(byte[] buffer) => _algorithm.ComputeHash(buffer);
    public byte[] ComputeHash(byte[] buffer, int offset, int count) => _algorithm.ComputeHash(buffer, offset, count);
    public byte[] ComputeHash(Stream inputStream) => _algorithm.ComputeHash(inputStream);
}
