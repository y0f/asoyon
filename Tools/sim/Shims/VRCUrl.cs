namespace VRC.SDKBase
{
    // Stands in for the SDK type so the Core sources compile without VRCSDKBase.dll and UnityEngine.
    public class VRCUrl
    {
        public static readonly VRCUrl Empty = new VRCUrl("");

        private readonly string url;

        public VRCUrl(string url)
        {
            this.url = url;
        }

        public string Get()
        {
            return url;
        }

        public override string ToString()
        {
            return url;
        }

        public override bool Equals(object obj)
        {
            VRCUrl other = obj as VRCUrl;
            return other != null && other.url == url;
        }

        public override int GetHashCode()
        {
            return url == null ? 0 : url.GetHashCode();
        }
    }
}
