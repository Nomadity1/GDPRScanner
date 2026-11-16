import { useId } from "react";
import { useTranslation } from "react-i18next";
import NetworkRequestDetails from "./NetworkRequestDetails";
import { countNetworkRequests } from "./countNetworkRequests";
import "./NetworkObservations.css";

const reviewOrder = ["analytics", "advertising", "consentManagement"];
const domainKey = request => request.domain?.toLowerCase() || null;
const serviceNames = {
  googleAnalyticsCollection: "Google Analytics",
  googleAdSenseScript: "Google AdSense",
  cookiebotScript: "Cookiebot",
};

function groupRequests(requests, keyOf) {
  const groups = new Map();
  for (const request of requests) {
    const key = keyOf(request);
    if (!groups.has(key)) groups.set(key, []);
    groups.get(key).push(request);
  }
  return groups;
}

function reviewReason(request, scenario) {
  const kind = request.assessment?.kind;
  if (kind === "consentManagement") return kind;
  if (scenario === "Accepted") return null;
  if (kind === "analytics" || kind === "advertising") return kind;
  return null;
}

function Requests({ requests, scenario, showDomain = false, showParty = true }) {
  return (
    <ul className="network-request-list">
      {requests.map(request => (
        <li key={request.id}>
          <NetworkRequestDetails
            request={request}
            showDomain={showDomain}
            showConsent={request.consentState !== scenario}
            showParty={showParty}
          />
        </li>
      ))}
    </ul>
  );
}

function DomainRequests({ domain, requests, scenario, showParty = true }) {
  const { t } = useTranslation();
  const count = countNetworkRequests(requests);
  const byResourceType = groupRequests(requests, request => request.resourceType || "other");

  return (
    <details className="network-domain">
      <summary>{domain ?? t("network.unknownDomain")} · {t("external.requests", { count })}</summary>
      <p className="network-domain-total">{t("network.totalRequests", { count })}</p>
      <ul className="network-resource-list" aria-label={t("network.resources")}>
        {[...byResourceType].map(([type, resources]) => (
          <li key={type}>
            {t(`network.resource.${type}`, { defaultValue: type })} · {countNetworkRequests(resources)}
          </li>
        ))}
      </ul>
      <details className="network-domain-requests">
        <summary>{t("network.showRequests", { count })}</summary>
        <Requests requests={requests} scenario={scenario} showParty={showParty} />
      </details>
    </details>
  );
}

export default function NetworkObservations({ observations = [], scenario = "BeforeConsent" }) {
  const { t, i18n } = useTranslation();
  const headingId = useId();
  const requestsByDomain = groupRequests(observations, domainKey);
  const externalDomains = [...requestsByDomain].filter(([domain, requests]) =>
    domain && requests.some(request => request.partyType === "ThirdParty"));
  const domainCount = requestsByDomain.size - Number(requestsByDomain.has(null));
  const requestCount = countNetworkRequests(observations);
  const byReview = groupRequests(observations, request => reviewReason(request, scenario));
  const otherExternal = groupRequests(
    (byReview.get(null) ?? []).filter(request => request.partyType === "ThirdParty"),
    domainKey,
  );
  const requestLabel = requests => t("external.requests", { count: countNetworkRequests(requests) });

  return (
    <section lang={i18n.resolvedLanguage} aria-labelledby={headingId}>
      <h2 id={headingId}>{t(`network.heading.${scenario}`)}</h2>
      <p className="network-summary">
        {t("external.requests", { count: requestCount })} ·{" "}
        {t("network.domains", { count: domainCount })} ·{" "}
        {t("network.externalDomains", { count: externalDomains.length })}
      </p>
      {observations.length === 0 && <p>{t("network.empty")}</p>}

      {reviewOrder.some(reason => byReview.has(reason)) && (
        <div className="network-review">
          <h3>{t("network.review")}</h3>
          {reviewOrder.map(reason => {
            const requests = byReview.get(reason);
            if (!requests?.length) return null;

            return (
              <div key={reason}>
                <h4>{t(`network.review.${reason}`)}</h4>
                {[...groupRequests(requests, domainKey)].map(([domain, related]) => {
                  const service = related.map(request => serviceNames[request.assessment?.reasonCode]).find(Boolean);
                  return (
                    <details className="network-review-entry" key={domain ?? ""}>
                      <summary>
                        {service && <strong>{service} · </strong>}
                        <span>{domain ?? t("network.unknownDomain")}</span>
                        <span className="network-review-timing">
                          {t(`network.observed.${scenario}`)} · {requestLabel(related)}
                        </span>
                      </summary>
                      <Requests requests={related} scenario={scenario} showDomain />
                    </details>
                  );
                })}
              </div>
            );
          })}
        </div>
      )}

      {otherExternal.size > 0 && (
        <div className="network-other-external">
          <h3>{t("network.otherExternal")}</h3>
          {[...otherExternal].map(([domain, requests]) => (
            <DomainRequests key={domain ?? ""} domain={domain} requests={requests} scenario={scenario} showParty={false} />
          ))}
        </div>
      )}

      {observations.length > 0 && (
        <details className="network-request-details">
          <summary>{t("network.all", { count: requestCount })}</summary>
          {[...requestsByDomain].sort(([, a], [, b]) => countNetworkRequests(b) - countNetworkRequests(a))
            .map(([domain, requests]) => (
              <DomainRequests key={domain ?? ""} domain={domain} requests={requests} scenario={scenario} />
            ))}
        </details>
      )}
    </section>
  );
}
