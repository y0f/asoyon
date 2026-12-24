using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL10 : AsoLintRule
    {
        public override string Id { get { return "L10"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            foreach (IdentifierNameSyntax name in AsoLintSyntax.All<IdentifierNameSyntax>(file.Root))
            {
                string text = name.Identifier.ValueText;
                if (text == "GetServerTimeInSeconds")
                {
                    if (!file.IsUdon || file.Name != "AsoPlayer.Shell.cs")
                    {
                        pass.Report(this, name, "GetServerTimeInSeconds is called only in AsoPlayer.Shell.cs; the kernel hands the clock on");
                    }
                }
                else if (text == "GetServerTimeInMilliseconds" || text == "GetNetworkDateTime")
                {
                    pass.Report(this, name, text + " is not used; the one clock is GetServerTimeInSeconds");
                }
            }
        }
    }
}
