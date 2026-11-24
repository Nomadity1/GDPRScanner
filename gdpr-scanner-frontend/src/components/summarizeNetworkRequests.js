import { countNetworkRequests } from "./countNetworkRequests";

export function summarizeNetworkRequests(requests) {
  const requestsByDomain = new Map();
  for (const request of requests) {
    const domain = request.domain?.toLowerCase() || null;
    if (!requestsByDomain.has(domain)) requestsByDomain.set(domain, []);
    requestsByDomain.get(domain).push(request);
  }
  return {
    requestsByDomain,
    requestCount: countNetworkRequests(requests),
    domainCount: requestsByDomain.size - Number(requestsByDomain.has(null)),
    externalDomainCount: [...requestsByDomain].filter(([domain, items]) =>
      domain && items.some(request => request.partyType === "ThirdParty")).length,
  };
}
