public sealed class ReviewRun
{
    public long Id { get; set; }
    public long ArticleId { get; set; }
    public DateTimeOffset CheckedAt { get; set; }
    public required string Report { get; set; }
}
