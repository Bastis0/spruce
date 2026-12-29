using Spruce.Core.Storage;

namespace Spruce.Core.Tests.Storage;

public class WorkspaceNameTests
{
    [Theory]
    [InlineData("Projekt A")]
    [InlineData("Kunde-2026")]
    [InlineData("Über.uns")]
    public void NameProblem_GueltigeNamen_KeinProblem(string name)
    {
        Assert.Null(WorkspaceRegistry.NameProblem(name));
    }

    [Theory]
    [InlineData(null, "Bitte einen Namen eingeben.")]
    [InlineData("", "Bitte einen Namen eingeben.")]
    [InlineData("   ", "Bitte einen Namen eingeben.")]
    [InlineData(".versteckt", "Der Name darf nicht mit einem Punkt beginnen.")]
    [InlineData("a..b", "Der Name darf „..“ nicht enthalten.")]
    [InlineData("a/b", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData("a:b", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData("a\u0001b", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData("a\tb", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData("a*b", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData("a|b", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData("a\"b", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData("a<b", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData("a>b", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData("a\\b", "Der Name enthält ein unzulässiges Zeichen (\\ / : * ? \" < > |).")]
    [InlineData("Ende.", "Der Name darf nicht mit Punkt oder Leerzeichen enden.")]
    [InlineData("con", "„con“ ist ein von Windows reservierter Name.")]
    [InlineData("LPT1.txt", "„LPT1“ ist ein von Windows reservierter Name.")]
    public void NameProblem_NenntDenGrundAufDeutsch(string? name, string expected)
    {
        Assert.Equal(expected, WorkspaceRegistry.NameProblem(name));
    }
}
