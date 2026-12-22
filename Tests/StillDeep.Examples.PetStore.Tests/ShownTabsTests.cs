using System.Text.RegularExpressions;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Tabs kept alive by the shell and animal avatars: rendered after each reload, business day read again,
/// notice visible in every mode, photo never overwritten by an older read, animal rows identified.
/// </summary>
public sealed partial class ShownTabsTests
{
    [GeneratedRegex(@"public async Task ShownAsync\(\)\s*\{(?<body>.*?)\n    \}", RegexOptions.Singleline)]
    private static partial Regex ShownBody();


}
