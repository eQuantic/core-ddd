namespace eQuantic.Core.Readme.Tests.NativeEngine.Walkthrough;

/// <summary>
/// Stops the program the other fixtures of this namespace need, so it comes after them: NUnit runs those with an
/// <c>[Order]</c> first, which is why they have one and this does not.
/// </summary>
/// <remarks>A test, and not the tear down of the program, because <c>dotnet test</c> succeeds when a tear down fails.</remarks>
[TestFixture]
public sealed class ShutdownTests
{
    [Test]
    public async Task The_program_stops_without_an_error() => await WalkthroughProgram.StopAsync();
}
