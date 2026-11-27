import { useId } from "react";
import { useTranslation } from "react-i18next";
import NetworkRequestDetails from "./NetworkRequestDetails";
import { countNetworkRequests } from "./countNetworkRequests";
import { summarizeNetworkRequests } from "./summarizeNetworkRequests";
import "./NetworkObservations.css";

function groupRequests(requests, keyOf) {
  const groups = new Map();
  for (const request of requests) {
    const key = keyOf(request);
    if (!groups.has(key)) groups.set(key, []);
    groups.get(key).push(request);
  }
  return groups;
}

function Requests({ requests, scenario }) {
  return (
    <ul className="network-request-list">
      {requests.map(request => (
        <li key={request.id}>
          <NetworkRequestDetails
            request={request}
            showConsent={request.consentState !== scenario}
          />
        </li>
      ))}
    </ul>
  );
}

function DomainRequests({ domain, requests, scenario }) {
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
        <Requests requests={requests} scenario={scenario} />
      </details>
    </details>
  );
}

export default function NetworkObservations({ observations = [], scenario = "BeforeConsent", listOnly = false }) {
  const { t, i18n } = useTranslation();
  const headingId = useId();
  const { requestsByDomain, requestCount, domainCount, externalDomainCount } = summarizeNetworkRequests(observations);
  const domainList = [...requestsByDomain].sort(([, a], [, b]) => countNetworkRequests(b) - countNetworkRequests(a))
    .map(([domain, requests]) => (
      <DomainRequests key={domain ?? ""} domain={domain} requests={requests} scenario={scenario} />
    ));
  if (listOnly) return (
    <div lang={i18n.resolvedLanguage}>
      {observations.length === 0 ? <p>{t("network.empty")}</p> : domainList}
    </div>
  );

  return (
    <section lang={i18n.resolvedLanguage} aria-labelledby={headingId}>
      <h2 id={headingId}>{t(`network.heading.${scenario}`)}</h2>
      <p className="network-summary">
        {t("external.requests", { count: requestCount })} ·{" "}
        {t("network.domains", { count: domainCount })} ·{" "}
        {t("network.externalDomains", { count: externalDomainCount })}
      </p>
      {observations.length === 0 && <p>{t("network.empty")}</p>}

      {observations.length > 0 && (
        <details className="network-request-details">
          <summary>{t("network.all", { count: requestCount })}</summary>
          {domainList}
        </details>
      )}
    </section>
  );
}
