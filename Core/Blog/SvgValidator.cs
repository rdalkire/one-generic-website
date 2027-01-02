using System.Xml;

namespace Core.Blog;

public static class SvgValidator
{
    public const int MaximumSvgLength = 64 * 1024;

    public static bool IsValid(string value)
    {
        var svg = value.Trim();
        if (svg.Length == 0 || svg.Length > MaximumSvgLength)
            return false;

        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };

            using var reader = XmlReader.Create(
                new StringReader(svg),
                settings);
            var document = new XmlDocument
            {
                XmlResolver = null
            };
            document.Load(reader);

            if (document.DocumentElement is not { } root ||
                root.Name != "svg" ||
                root.NamespaceURI != "http://www.w3.org/2000/svg")
                return false;

            foreach (var node in document.SelectNodes("//*")?.Cast<XmlNode>() ?? [])
            {
                if (node is not XmlElement element)
                    continue;
                if (element.NamespaceURI != "http://www.w3.org/2000/svg")
                    return false;
                if (element.LocalName.Equals("script", StringComparison.OrdinalIgnoreCase) ||
                    element.LocalName.Equals("foreignObject", StringComparison.OrdinalIgnoreCase))
                    return false;

                foreach (XmlAttribute attribute in element.Attributes)
                {
                    var name = attribute.LocalName;
                    if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase))
                        return false;

                    var attributeValue = attribute.Value.Trim();
                    if (HasExternalReference(name, attributeValue))
                        return false;
                }
            }

            foreach (XmlNode node in document.ChildNodes)
            {
                if (node is XmlProcessingInstruction)
                    return false;
            }

            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    private static bool HasExternalReference(string attributeName, string value)
    {
        if (attributeName.Equals("href", StringComparison.OrdinalIgnoreCase) ||
            attributeName.Equals("src", StringComparison.OrdinalIgnoreCase) ||
            attributeName.Equals("data", StringComparison.OrdinalIgnoreCase))
            return value.Length > 0 &&
                   !value.StartsWith('#') &&
                   (value.Contains(':') || value.StartsWith("//"));

        return value.Contains("url(", StringComparison.OrdinalIgnoreCase) ||
               value.Contains("javascript:", StringComparison.OrdinalIgnoreCase);
    }
}
