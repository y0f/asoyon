// asoyon by y0f (jonathan)
namespace Asoyon.Editor
{
    public sealed class AsoWebAnswer
    {
        // 0 when the site could not be reached; Problem then says why.
        public int Status;
        public string Problem = "";
        public string ContentType = "";
        // Cut at the byte limit of the request.
        public string Text = "";

        public bool Ok
        {
            get { return Status >= 200 && Status < 300; }
        }
    }
}
