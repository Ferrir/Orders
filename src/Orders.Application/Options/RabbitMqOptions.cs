namespace Orders.Application.Options;

public class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string OrderCreatedQueue { get; set; } = string.Empty;
}
