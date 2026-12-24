using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL8 : AsoLintRule
    {
        public override string Id { get { return "L8"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            if (file.IsUdon && (file.Name == "AsoPlayer.cs" || file.Name == "AsoQueueStore.cs" || file.Name == "AsoHistoryStore.cs")) return;
            foreach (AttributeSyntax attribute in AsoLintSyntax.All<AttributeSyntax>(file.Root))
            {
                if (AsoLintSyntax.IsAttribute(attribute, "UdonSynced"))
                {
                    pass.Report(this, attribute, "[UdonSynced] appears only in AsoPlayer.cs, AsoQueueStore.cs and AsoHistoryStore.cs");
                }
            }
        }
    }
}
