export function countNetworkRequests(observations = []) {
  return observations.reduce((total, request) => total + (request.occurrenceCount ?? 1), 0);
}
