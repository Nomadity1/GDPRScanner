import { useId, useState } from "react";
import { useTranslation } from "react-i18next";
import NetworkRequestDetails from "./NetworkRequestDetails";
import { countNetworkRequests } from "./countNetworkRequests";
import "./ConsentResult.css";
import "./ExternalConnections.css";

const scenarioOrder = ["BeforeConsent", "Rejected", "Accepted"];
const endpointServices = {
  googleAnalyticsCollection: "Google Analytics",
  googleAdSenseScript: "Google AdSense",
  cookiebotScript: "Cookiebot",
};

function requiresReview(assessment, state) {
  return (state === "BeforeConsent" || state === "Rejected") &&
    (assessment?.kind === "analytics" || assessment?.kind === "advertising");
}

function requestCount(stage) {
  return stage.requests.length ? countNetworkRequests(stage.requests) : stage.savedCount;
}

function domainCount(domain) {
  return [...domain.stages.values()].reduce((total, stage) => total + requestCount(stage), 0);
}

function groupConnections(result, requestsByState) {
  const domains = new Map();

  function getStage(host, state) {
    const name = host.toLowerCase();
    if (!domains.has(name)) domains.set(name, { name, stages: new Map(), service: null, serviceCategory: null, reviewFirst: false });
    const domain = domains.get(name);
    if (!domain.stages.has(state)) {
      domain.stages.set(state, { savedCount: 0, requests: [] });
    }
    return { domain, stage: domain.stages.get(state) };
  }

  for (const item of result?.observations ?? []) {
    const { domain, stage } = getStage(item.domain, item.consentState);
    stage.savedCount = item.requestCount ?? 0;
    domain.service ??= item.serviceName;
    domain.serviceCategory ??= item.serviceCategory;
  }

  for (const [state, requests] of Object.entries(requestsByState)) {
    for (const request of requests ?? []) {
      if (request.partyType !== "ThirdParty" || !request.domain) continue;
      const { domain, stage } = getStage(request.domain, state);
      stage.requests.push(request);
      domain.service ??= endpointServices[request.assessment?.reasonCode];
      domain.reviewFirst ||= requiresReview(request.assessment, state);
    }
  }

  return [...domains.values()].sort((left, right) => left.name.localeCompare(right.name));
}

function groupServices(domains) {
  const services = new Map();
  for (const domain of domains) {
    if (!domain.service) continue;
    if (!services.has(domain.service)) services.set(domain.service, []);
    services.get(domain.service).push(domain);
  }
  return services;
}

function RequestReason({ assessment }) {
  const { t, i18n } = useTranslation();
  if (!assessment) return null;

  const key = `external.reason.${assessment.reasonCode}`;
  const translation = i18n.exists(key) ? t(key) : null;
  const reason = translation ?? assessment.reason;
  return reason ? <p className="external-request-reason" lang={translation ? undefined : "en"}>{reason}</p> : null;
}

function PolicyReference({ reference }) {
  const { t } = useTranslation();
  const status = reference?.status ?? "Unavailable";
  const sourceUrl = reference?.sourceUrl;
  const source = typeof sourceUrl === "string" && URL.canParse(sourceUrl) ? new URL(sourceUrl) : null;
  const safeSource = source && ["http:", "https:"].includes(source.protocol);

  return (
    <div className="external-policy">
      <p>
        <strong>{t("external.policy.title")}:</strong>{" "}
        {t(`external.policy.${status}`, { defaultValue: t("external.policy.Unavailable") })}
      </p>
      {reference?.excerpt && (
        <details>
          <summary>{t("external.policy.showExcerpt")}</summary>
          <blockquote>{reference.excerpt}</blockquote>
        </details>
      )}
      {safeSource && <a href={source.href} target="_blank" rel="noopener noreferrer">{t("external.policy.open")}</a>}
    </div>
  );
}

function PhaseBadge({ state }) {
  const { t } = useTranslation();
  return <span className="external-phase" data-state={state}>{t(`external.phase.${state}`, {
    defaultValue: t("external.phase.Unknown"),
  })}</span>;
}

function DomainEvidence({ domain, hidePurposes = false, servicePurpose }) {
  const { t } = useTranslation();
  const stages = [...domain.stages];
  const requestStages = stages.filter(([, stage]) => stage.requests.length > 0);
  const requests = requestStages.flatMap(([, stage]) => stage.requests);
  const resourceCounts = new Map();
  for (const request of requests) {
    const type = request.resourceType || "other";
    resourceCounts.set(type, (resourceCounts.get(type) ?? 0) + (request.occurrenceCount ?? 1));
  }
  const purposes = [...new Set(requests.map(request => request.assessment?.kind)
    .filter(kind => kind && kind !== "unknown" && kind !== servicePurpose))];

  return (
    <>
      {!hidePurposes && purposes.length > 0 && (
        <p>{purposes.map(kind => t(`external.kind.${kind}`)).join(" · ")}</p>
      )}
      {resourceCounts.size > 0 && (
        <ul className="external-resources" aria-label={t("network.resources")}>
          {[...resourceCounts].map(([type, count]) => (
            <li key={type}>{t(`network.resource.${type}`, { defaultValue: type })} · {count}</li>
          ))}
        </ul>
      )}
      <ul className="external-stages">
        {stages.map(([state, stage]) => (
          <li key={state}><PhaseBadge state={state} /> {requestCount(stage) > 0
            ? t("external.requests", { count: requestCount(stage) })
            : t("external.cookieOnly")}</li>
        ))}
      </ul>
      {requests.length > 0 && (
        <details className="external-individual">
          <summary>{t("network.showRequests", { count: countNetworkRequests(requests) })}</summary>
          {requestStages.map(([state, stage]) => (
            <div key={state} className="external-request-phase">
              {requestStages.length > 1 && <PhaseBadge state={state} />}
              <ul className="network-request-list">
                {stage.requests.map(request => (
                  <li key={request.id}>
                    <NetworkRequestDetails request={request} showParty={false}
                      showConsent={Boolean(request.consentState && request.consentState !== state)}>
                      <RequestReason assessment={request.assessment} />
                    </NetworkRequestDetails>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </details>
      )}
    </>
  );
}

function getServicePurpose(category, requests) {
  const assessedPurpose = requests.map(request => request.assessment?.kind)
    .find(kind => ["analytics", "advertising", "consentManagement"].includes(kind));
  return assessedPurpose ?? { Analytics: "analytics", Video: "video" }[category];
}

function DomainRow({ domain, reviewed = false, onlyAfterYes = false, reference, showPolicy = false, showService = true, showReviewBadge = true }) {
  const { t } = useTranslation();
  const count = domainCount(domain);
  const stages = [...domain.stages];
  const assessedRequests = stages.flatMap(([state, stage]) => stage.requests
    .filter(request => requiresReview(request.assessment, state)));
  const path = reviewed ? assessedRequests.find(request => request.assessment.path)?.assessment.path : null;
  const requests = stages.flatMap(([, stage]) => stage.requests);
  const servicePurpose = !reviewed && domain.service ? getServicePurpose(domain.serviceCategory, requests) : null;
  const hasPurpose = requests.some(({ assessment }) => assessment?.kind && assessment.kind !== "unknown");

  return (
    <details className="external-domain-row">
      <summary>
        <span className="external-domain-name">{domain.name}</span>
        {path && <code className="external-path-preview">{path}</code>}
        {!reviewed && showService && domain.service && (
          <small>
            <span>{domain.service}</span>
            {servicePurpose && <> · <span>{t(`external.servicePurpose.${servicePurpose}`)}</span></>}
          </small>
        )}
        {!reviewed && showReviewBadge && domain.reviewFirst && <span className="network-review-badge">{t("external.reviewFirst")}</span>}
        {!reviewed && (
          <span className="external-domain-count">{count > 0
            ? t("external.requests", { count })
            : t("external.cookieOnly")}</span>
        )}
      </summary>
      <div className="external-domain-body">
        {!reviewed && onlyAfterYes && <p>{t("external.serviceOnlyYes", { service: domain.service })}</p>}
        {!reviewed && count > 0 && !domain.service && !hasPurpose && (
          <p>{t("external.unclassified")}</p>
        )}
        <DomainEvidence domain={domain} hidePurposes={reviewed} servicePurpose={servicePurpose} />
        {showPolicy && <PolicyReference reference={reference} />}
      </div>
    </details>
  );
}

function observedRequestStates(domains) {
  return new Set(domains.flatMap(domain => [...domain.stages]
    .filter(([, stage]) => requestCount(stage) > 0).map(([state]) => state)));
}

function ReviewCard({ service, domains, reference }) {
  const { t } = useTranslation();
  const statesWithRequests = observedRequestStates(domains);
  const observedStates = scenarioOrder.filter(state => statesWithRequests.has(state));
  const reviewStates = observedStates.filter(state => domains.some(domain =>
    domain.stages.get(state)?.requests.some(request => requiresReview(request.assessment, state))));
  const purposes = new Set(domains.flatMap(domain => reviewStates.flatMap(state =>
    (domain.stages.get(state)?.requests ?? [])
      .filter(request => requiresReview(request.assessment, state))
      .map(request => request.assessment.kind))));

  return (
    <article className="external-review-card">
      <header>
        <h5>{service}</h5>
      </header>
      <p className="external-purpose">{[...purposes].map(kind => t(`external.kind.${kind}`)).join(" · ")}</p>
      <ul className="external-stages">
        {observedStates.map(state => <li key={state}><PhaseBadge state={state} /></li>)}
      </ul>
      <PolicyReference reference={reference} />
      <strong className="external-connection-label">{t("external.observedConnection")}</strong>
      {domains.map(domain => <DomainRow key={domain.name} domain={domain} reviewed />)}
    </article>
  );
}

export default function ExternalConnections({ result, requestsByState = {}, loading, children }) {
  const { t } = useTranslation();
  const [selection, setSelection] = useState(null);
  const panelId = useId();
  const headingId = useId();
  const domains = groupConnections(result, requestsByState);
  const measured = Array.isArray(result?.observations) || Object.values(requestsByState).some(Array.isArray);
  const completeComparison = scenarioOrder.every(state => Array.isArray(requestsByState[state]));
  const services = groupServices(domains);
  const reviewedServices = new Map([...services].filter(([, entries]) => entries.some(domain => domain.reviewFirst)));
  const standaloneReview = domains.filter(domain => domain.reviewFirst && !domain.service);
  const otherDomains = domains.filter(domain => !reviewedServices.has(domain.service) && !domain.reviewFirst);
  const reviewCount = reviewedServices.size + standaloneReview.length;
  const references = new Map((result?.policyReferences ?? []).map(reference => [reference.serviceName, reference]));
  const view = selection;
  const summaries = [
    ["all", "external.allDomains", domains.length],
    ["services", "external.serviceCount", services.size],
    ["review", "external.reviewFirst", reviewCount],
    ["other", "external.otherDomains", otherDomains.length],
  ];
  const emptyMessages = { all: "external.none", services: "external.noServices", review: "external.noPriority", other: "external.noOtherDomains" };

  function domainRows(entries, { showService = true, showPolicy = true, showReviewBadge = true } = {}) {
    return entries.map(domain => {
      const serviceDomains = services.get(domain.service);
      const firstDomain = serviceDomains?.[0] === domain;
      const states = firstDomain ? observedRequestStates(serviceDomains) : null;
      const onlyAfterYes = completeComparison && states?.size === 1 && states.has("Accepted");
      return <DomainRow key={domain.name} domain={domain} onlyAfterYes={onlyAfterYes}
        reference={references.get(domain.service)} showPolicy={showPolicy && firstDomain} showService={showService} showReviewBadge={showReviewBadge} />;
    });
  }

  const shownDomains = view === "other" ? otherDomains : domains;
  const empty = view === "services" ? services.size === 0 : view === "review" ? reviewCount === 0 : shownDomains.length === 0;

  return (
    <section className="external-connections" aria-label={t("external.title")}>
      <header className="consent-card-heading">
        <span className="consent-card-icon" aria-hidden="true"><span className="external-link-icon" /></span>
        <h3>{t("external.title")}</h3>
      </header>
      <p className="external-secondary">{t("external.measurementScope")}</p>
      {domains.length === 0 && !measured ? (
        <p>{t(loading ? "external.loading" : "external.unavailable")}</p>
      ) : (
        <>
          <div className="external-counts" role="group" aria-label={t("external.views")}>
            {summaries.map(([key, label, count]) => (
              <button type="button" className="external-count-button" key={key}
                aria-pressed={view === key} aria-expanded={view === key}
                aria-controls={view === key ? panelId : undefined}
                aria-label={t("external.showView", { view: t(label), count })}
                onClick={() => setSelection(current => current === key ? null : key)}>
                <span id={view === key ? headingId : undefined} className="external-count-label">{t(label)}</span>
                <strong className="external-count-number">{count}</strong>
              </button>
            ))}
          </div>
          {view && <section id={panelId} className="external-view-panel" aria-labelledby={headingId}>
            {view === "review" && !empty && <p className="external-secondary">{t("external.reviewScope")}</p>}
            {view === "other" && !empty && <p className="external-secondary">{t("external.otherIntro")}</p>}
            {empty ? <p>{t(emptyMessages[view])}</p> : view === "review" ? (
              <>
                {[...reviewedServices].map(([service, entries]) => (
                  <ReviewCard key={service} service={service} domains={entries} reference={references.get(service)} />
                ))}
                {standaloneReview.length > 0 && <div className="external-domain-list">{domainRows(standaloneReview, { showReviewBadge: false })}</div>}
              </>
            ) : view === "services" ? (
              [...services].map(([service, entries]) => {
                const requests = entries.flatMap(domain => [...domain.stages.values()].flatMap(stage => stage.requests));
                const purpose = getServicePurpose(entries[0].serviceCategory, requests);
                return (
                  <section className="external-service-group" key={service} aria-label={service}>
                    <header>
                      <h5>{service}</h5>
                      {purpose && <p className="external-secondary">{t(`external.servicePurpose.${purpose}`)}</p>}
                    </header>
                    <div className="external-domain-list">{domainRows(entries, { showService: false, showPolicy: false })}</div>
                    <PolicyReference reference={references.get(service)} />
                  </section>
                );
              })
            ) : (
              <div className="external-domain-list">{domainRows(shownDomains)}</div>
            )}
          </section>}
        </>
      )}
      {children}
    </section>
  );
}
