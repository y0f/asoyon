namespace Asoyon.Tests
{
    public abstract class AsoLintRule
    {
        public abstract string Id { get; }
        public abstract void Check(AsoLintPass pass, AsoLintFile file);
    }
}
