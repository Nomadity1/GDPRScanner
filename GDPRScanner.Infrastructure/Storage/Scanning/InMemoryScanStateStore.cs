using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.Scanning;
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Infrastructure.Storage.Scanning
{
    public class InMemoryScanStateStore : IScanStateStore
    {
        // Connects every Scan-Id to its ScanState
        private readonly Dictionary<Guid, ScanState> _states = new();

        // Uses for protecting the dictionary from concurrent access
        private readonly object _lock = new();

        public void Add(ScanState state)
        {
            //Validate the input parameter
            ArgumentNullException.ThrowIfNull(state);

            lock (_lock)
            {

                // Add through the dictionary, if the key already exists, throw an exception
                // Sa vi can not add a ScanState with the same Id twice
                _states.Add(state.Id, Copy(state));
            }
        }

        public ScanState? Get(Guid scanId)
        {
            lock (_lock)
            {
                // Try to get the ScanState from the dictionary, if it does not exist, return null
                if (_states.TryGetValue(scanId, out var state))
                {
                    // Return a copy of the ScanState to avoid external modification of the internal state
                    return Copy(state);
                }
                return null;
            }
        }
        public void Update(ScanState state)
        {
            //Validate the input parameter
            ArgumentNullException.ThrowIfNull(state);

            lock (_lock)
            {
                // Stopp if the ScanState with the given Id does not exist in the dictionary, throw an exception
                if (!_states.ContainsKey(state.Id))
                {
                    throw new KeyNotFoundException(
                        $"ScanState with Id {state.Id} was not found.");

                }
                // Update the old ScanState in the dictionary with a copy of the new state
                _states[state.Id] = Copy(state);
            }
        }

        private static ScanState Copy(ScanState state)
        {
            // Create a new ScanState object with the same properties as the original
            return new ScanState
            {
                Id = state.Id,
                Url = state.Url,
                Status = state.Status,
                Phase = state.Phase,
                Revision = state.Revision,
                CreatedAtUtc = state.CreatedAtUtc,
                StartedAtUtc = state.StartedAtUtc,
                CompletedAtUtc = state.CompletedAtUtc,
                ErrorMessage = state.ErrorMessage,
                CookieInformationObservation = state.CookieInformationObservation,
                BeforeChoiceCookieSnapshotCount = state.BeforeChoiceCookieSnapshotCount,
                FormStatus = state.FormStatus
            };
        }
    }
}
