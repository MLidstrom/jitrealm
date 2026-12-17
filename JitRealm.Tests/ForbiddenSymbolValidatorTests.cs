using JitRealm.Mud.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace JitRealm.Tests;

public sealed class ForbiddenSymbolValidatorTests
{
    // Compiles the same way ObjectManager does for world code.
    private static ForbiddenSymbolValidator.ValidationResult Validate(string code)
    {
        var compilation = CSharpCompilation.Create(
            "ValidatorTest",
            new[] { CSharpSyntaxTree.ParseText(code) },
            SafeReferences.GetSafeReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        return new ForbiddenSymbolValidator().Validate(compilation);
    }

    [Theory]
    [InlineData("using System.IO; class C { }")]
    [InlineData("using System.Net.Sockets; class C { }")]
    [InlineData("using System.Diagnostics; class C { }")]
    [InlineData("class C { void M() => System.IO.File.Delete(\"x\"); }")]
    [InlineData("class C { string M() => System.Environment.MachineName; }")]
    [InlineData("class C { string M() => global::System.Environment.MachineName; }")]
    [InlineData("using System; class C { object M() => Activator.CreateInstance<C>(); }")]
    [InlineData("class C { void M() => new System.Threading.Thread(() => { }).Start(); }")]
    [InlineData("class C { object M() => \"\".GetType().Assembly; }")]
    public void Validate_RejectsForbiddenApis(string code)
    {
        var result = Validate(code);

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Theory]
    [InlineData("using System.Linq; class C { int M() => new[] { 1, 2 }.Sum(); }")]
    [InlineData("using System.Collections.Generic; class C { List<string> Names = new(); }")]
    [InlineData("using System.Threading.Tasks; class C { Task M() => Task.CompletedTask; }")]
    [InlineData("using System.Text.RegularExpressions; class C { bool M() => Regex.IsMatch(\"a\", \"a\"); }")]
    public void Validate_AllowsOrdinaryWorldCode(string code)
    {
        var result = Validate(code);

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }

    // The ways into the server that the security plan (S5) found open
    [Theory]
    [InlineData("class C { object M() => new JitRealm.Mud.Players.PlayerAccountService(new JitRealm.Mud.Configuration.DriverSettings()); }")]
    [InlineData("using JitRealm.Mud.Players; class C { PlayerAccountService? Accounts; }")]
    [InlineData("class C { object M() => new JitRealm.Mud.BanManager(\"x\"); }")]
    [InlineData("class C { object M() => JitRealm.Mud.Network.Ssh.SshHostKey.LoadOrCreate(\"x\"); }")]
    [InlineData("class C { object M(JitRealm.Mud.Configuration.DriverSettings s) => s; }")]
    [InlineData("using System; class C { void M() => Console.ReadLine(); }")]
    [InlineData("using System.Reflection; class C { object M() => typeof(C).GetRuntimeMethods(); }")]
    public void Validate_RejectsDriverInternalsReflectionAndTheConsole(string code)
    {
        Assert.False(Validate(code).IsValid);
    }

    [Theory]
    [InlineData("using JitRealm.Mud; class C : MudObjectBase { public override string Name => Grammar.Capitalize(\"x\"); }")]
    [InlineData("using JitRealm.Mud; class C { IMudContext? Ctx; JitRealm.Mud.AI.NpcHistory? M() => null; }", false)]
    // Accepted: whoever writes world code is trusted with the server (SECURITY.md)
    [InlineData("using System.Threading.Tasks; class C { Task M() => Task.Run(() => { }); }")]
    public void Validate_AllowsOnlyListedDriverClasses(string code, bool allowed = true)
    {
        Assert.Equal(allowed, Validate(code).IsValid);
    }

    [Fact]
    public void Validate_ReportsLineNumber()
    {
        var result = Validate("class C { }\nclass D { string M() => System.Environment.MachineName; }");

        Assert.Contains(result.Errors, e => e.StartsWith("Line 2:"));
    }
}
