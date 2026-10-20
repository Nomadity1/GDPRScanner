using GDPRScanner.Domain.Entities.Scanning;

namespace GDPRScanner.Application.Abstractions.Scanning
{
    public interface IScanStateStore
    {
        // Adds a new scan state to the storage
        void Add(ScanState state);

        // Retrieves a scan state by its unique identifier
        ScanState? Get(Guid scanId);

        // Updates an existing scan state in the storage
        void Update(ScanState state); 
    }
}
