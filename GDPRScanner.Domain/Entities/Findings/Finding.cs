using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Domain.Entities.Findings
{
    // Class to represent a finding and associated properties
    public sealed class Finding
    {
        // Id, Type, Title, and Description
        public Guid Id { get; private set; }
        public string RuleId { get; private set; } = string.Empty;
        public FindingType Type { get; private set; }
        public string Title { get; private set; } = string.Empty;
        public string Description { get; private set; } = string.Empty;

        public IReadOnlyCollection<string>? FormFieldCategories { get; init; }

        // Read-only collection of supporting observation IDs
        public IReadOnlyCollection<Guid> SupportingObservationIds =>
            _supportingObservationIds.AsReadOnly();

        // Private list to hold supporting observation IDs
        private readonly List<Guid> _supportingObservationIds = [];

        // Private constructor to prevent direct instantiation
        private Finding() 
        {
        }

        // Constructor to create a new finding with required properties and supporting observation IDs
        public Finding(
            string ruleId,
            FindingType type,
            string title,
            string description,
            IEnumerable<Guid> supportingObservationIds)
        {
            // Ensure content
            if (string.IsNullOrWhiteSpace(ruleId))
                throw new ArgumentException(
                    "Rule ID is required.", nameof(ruleId));

            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException(
                    "Title is required.", nameof(title));

            if (string.IsNullOrWhiteSpace(description))
                throw new ArgumentException(
                    "Description is required.", nameof(description));

            ArgumentNullException.ThrowIfNull(supportingObservationIds);

            var observationIds = supportingObservationIds
                .Distinct()
                .ToList();
            // Ensure content
            if (observationIds.Any(id => id == Guid.Empty))
            {
                throw new ArgumentException(
                    "Observation IDs cannot be empty.",
                    nameof(supportingObservationIds));
            }

            if (observationIds.Count == 0)
            {
                throw new ArgumentException(
                    "At least one supporting observation is required.",
                    nameof(supportingObservationIds));
            }

            // Initialize properties
            Id = Guid.NewGuid();
            RuleId = ruleId;
            Type = type;
            Title = title;
            Description = description;

            // Add supporting observation IDs to the private list
            _supportingObservationIds.AddRange(observationIds);
        }
    }
}
