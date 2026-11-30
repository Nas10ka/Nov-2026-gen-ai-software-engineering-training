using System.Xml;
using System.Xml.Linq;
using SupportTickets.Api.Models;

namespace SupportTickets.Api.Services.Importers;

public sealed class XmlTicketParser : ITicketParser
{
    public string Format => "xml";

    public IReadOnlyList<CreateTicketRequest> Parse(Stream stream)
    {
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreWhitespace = true
            };

            using var reader = XmlReader.Create(stream, settings);
            var doc = XDocument.Load(reader);

            if (doc.Root is null || !string.Equals(doc.Root.Name.LocalName, "tickets", StringComparison.OrdinalIgnoreCase))
            {
                throw new FormatException("XML import root element must be <tickets>.");
            }

            var ticketElements = doc.Root.Elements()
                .Where(e => string.Equals(e.Name.LocalName, "ticket", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (ticketElements.Count == 0)
            {
                throw new FormatException("XML file contains no <ticket> elements.");
            }

            var records = new List<CreateTicketRequest>(ticketElements.Count);
            foreach (var el in ticketElements)
            {
                var tags = el.Element("tags")?.Elements("tag")
                    .Select(t => t.Value.Trim())
                    .Where(t => !string.IsNullOrEmpty(t))
                    .ToList() ?? new List<string>();

                var metaEl = el.Element("metadata");
                TicketMetadataDto? metadata = metaEl is not null
                    ? new TicketMetadataDto
                    {
                        Source = ElementValue(metaEl, "source"),
                        Browser = ElementValue(metaEl, "browser"),
                        DeviceType = ElementValue(metaEl, "device_type")
                    }
                    : null;

                records.Add(new CreateTicketRequest
                {
                    CustomerId = ElementValue(el, "customer_id"),
                    CustomerEmail = ElementValue(el, "customer_email"),
                    CustomerName = ElementValue(el, "customer_name"),
                    Subject = ElementValue(el, "subject"),
                    Description = ElementValue(el, "description"),
                    Category = ElementValue(el, "category"),
                    Priority = ElementValue(el, "priority"),
                    Status = ElementValue(el, "status"),
                    AssignedTo = ElementValue(el, "assigned_to"),
                    Tags = tags,
                    Metadata = metadata
                });
            }

            return records;
        }
        catch (XmlException ex)
        {
            throw new FormatException($"Malformed or unsafe XML file: {ex.Message}", ex);
        }
    }

    private static string? ElementValue(XElement parent, string name)
    {
        var value = parent.Element(name)?.Value;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
