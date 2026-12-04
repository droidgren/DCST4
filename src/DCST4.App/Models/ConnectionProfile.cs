using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace DCST4.Models
{
    /// <summary>A saved destination. Carried over from DMWLT4.</summary>
    public class ConnectionProfile
    {
        public string Name { get; set; }
        public string CallingAET { get; set; }
        public string ServerAET { get; set; }
        public string ServerHost { get; set; }
        public int ServerPort { get; set; }
        public bool UseTLS { get; set; }
        public bool TlsIgnoreCertErrors { get; set; }
        public string TlsClientCertThumbprint { get; set; }
        /// <summary>A separate Query/Retrieve server. Missing in profiles from before 1.13.0, which then read as off.</summary>
        public bool QrUseSeparateServer { get; set; }
        public string QrServerAET { get; set; }
        public string QrServerHost { get; set; }
        public int QrServerPort { get; set; } = 104;
        /// <summary>The disk wall of the destination's host. 0 when not known, as in profiles from before 1.14.0.</summary>
        public double DiskWallMegabytesPerSecond { get; set; }
        public double DiskWallFilesPerSecond { get; set; }
        public string DiskWallNote { get; set; }

        public override string ToString() => Name;

        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(List<ConnectionProfile>));

        public static string Serialize(IEnumerable<ConnectionProfile> profiles)
        {
            using (var writer = new StringWriter())
            {
                Serializer.Serialize(writer, new List<ConnectionProfile>(profiles));
                return writer.ToString();
            }
        }

        /// <summary>Reads profiles from XML. Throws on invalid XML; an empty string gives an empty list.</summary>
        public static List<ConnectionProfile> Deserialize(string xml)
        {
            if (string.IsNullOrWhiteSpace(xml)) return new List<ConnectionProfile>();
            using (var reader = new StringReader(xml))
            {
                return (List<ConnectionProfile>)Serializer.Deserialize(reader) ?? new List<ConnectionProfile>();
            }
        }
    }
}
