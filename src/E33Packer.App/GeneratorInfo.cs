using E33ModEditor.Core.Packer;

namespace E33Packer.App;

/// <summary>
/// Version and pack-name constants shared by the UI, manifests and tests.
/// Keep the revision in sync with the shipped 1.5.0 HOTFIX container names
/// (<c>ExpeditionInfinity_&lt;seed&gt;_v1.5.0_HOTFIX_P</c>).
/// </summary>
public static class GeneratorInfo
{
    public const string AppVersion = "1.5.0 HOTFIX";
    public const string PackRevision = "_v1.5.0_HOTFIX";

    public static string PackName(int seed) =>
        FullPackKit.ModNameFor(seed, PackRevision);
}
