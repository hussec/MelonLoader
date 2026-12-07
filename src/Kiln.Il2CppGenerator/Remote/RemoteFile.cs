namespace Kiln.Il2CppGenerator.Remote;

/// <summary>A file the generator needs, where it comes from, and where it is kept once fetched.</summary>
internal sealed class RemoteFile
{
    /// <summary>What the file is, in words fit for a log line: "Cpp2IL 2022.1.0".</summary>
    public string Description { get; }

    public string Address { get; }

    /// <summary>Full path of the cached copy. A file already here is used as it is.</summary>
    public string Destination { get; }

    public RemoteFile(string description, string address, string destination)
    {
        Description = description;
        Address = address;
        Destination = destination;
    }
}
