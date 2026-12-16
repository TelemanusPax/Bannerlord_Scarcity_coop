namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>
    /// A file setup downloads: where it comes from, and the one version it accepts. Whatever arrives is compared with the
    /// SHA-256 written here, so a changed or broken file is refused whoever sent it.
    /// </summary>
    public sealed class PinnedFile
    {
        public PinnedFile(string what, string name, string url, string page, string sha256, long size)
        {
            What = what;
            Name = name;
            Url = url;
            Page = page;
            Sha256 = sha256;
            Size = size;
        }

        /// <summary>What it is, for the player ("Coop v0.1.9").</summary>
        public string What { get; }

        public string Name { get; }
        public string Url { get; }

        /// <summary>Where to get it with a browser.</summary>
        public string Page { get; }

        public string Sha256 { get; }
        public long Size { get; }
    }

    /// <summary>A module that comes out of a <see cref="PinnedFile"/>, and the list of files it has to consist of.</summary>
    public sealed class PinnedModule
    {
        public PinnedModule(string id, string name, string version, PinnedFile zip, string zipFolder, string manifestResource)
        {
            Id = id;
            Name = name;
            Version = version;
            Zip = zip;
            ZipFolder = zipFolder;
            ManifestResource = manifestResource;
        }

        public string Id { get; }

        /// <summary>The name its SubModule.xml gives, which the game's launcher shows.</summary>
        public string Name { get; }

        public string Version { get; }
        public PinnedFile Zip { get; }

        /// <summary>The folder inside the zip that becomes Modules\{Id}.</summary>
        public string ZipFolder { get; }

        /// <summary>The embedded list of its files with their SHA-256 (Payload\*.sha256).</summary>
        public string ManifestResource { get; }
    }
}
