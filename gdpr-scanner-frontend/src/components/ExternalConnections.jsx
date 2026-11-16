import { useTranslation } from "react-i18next";
import ConsentStateBadge from "./ConsentStateBadge";
import { countNetworkRequests } from "./countNetworkRequests";

function groupConnections(result, requestsByState) {
  const domains = new Map();

  function getStage(host, state) {
    const name = host.toLowerCase();
    if (!domains.has(name)) domains.set(name, { name, stages: new Map(), service: null, reviewFirst: false });
    const domain = domains.get(name);
    if (!domain.stages.has(state)) {
      domain.stages.set(state, { savedCount: 0, requests: [], assessments: new Map() });
    }
    return { domain, stage: domain.stages.get(state) };
  }

  for (const item of result?.observations ?? []) {
    const { domain, stage } = getStage(item.domain, item.consentState);
    stage.savedCount = item.requestCount ?? 0;
    domain.service ??= item.serviceName;
  }

  for (const [state, requests] of Object.entries(requestsByState)) {
    for (const request of requests ?? []) {
      if (request.partyType !== "ThirdParty" || !request.domain) continue;
      const { domain, stage } = getStage(request.domain, state);
      stage.requests.push(request);
      const assessment = request.assessment;
      if (!assessment) continue;

      // Group routes without exposing request query strings in this list.
      stage.assessments.set(JSON.stringify([assessment.kind, assessment.path, assessment.reasonCode ?? assessment.reason]), assessment);
      domain.reviewFirst ||= assessment.reviewFirst === true;
    }
  }

  return [...domains.values()].sort((a, b) =>
    Number(b.reviewFirst) - Number(a.reviewFirst) || a.name.localeCompare(b.name));
}

function requestCount(stage) {
  return stage.requests.length
    ? countNetworkRequests(stage.requests)
    : stage.savedCount;
}

const scenarioOrder = ["BeforeConsent", "Rejected", "Accepted"];

function getServiceContacts(domains) {
  const services = new Map();
  for (const { service, stages } of domains) {
    if (!service) continue;

    for (const [state, stage] of stages) {
      if (!scenarioOrder.includes(state) || requestCount(stage) === 0) continue;
      if (!services.has(service)) services.set(service, new Set());
      services.get(service).add(state);
    }
  }
  return [...services].sort(([left, leftStates], [right, rightStates]) =>
    scenarioOrder.findIndex(state => leftStates.has(state)) - scenarioOrder.findIndex(state => rightStates.has(state)) ||
    left.localeCompare(right));
}

function RequestReason({ assessment }) {
  const { t, i18n } = useTranslation();
  const key = `external.reason.${assessment.reasonCode}`;
  const translation = i18n.exists(key) ? t(key) : null;
  const reason = translation ?? assessment.reason;
  return reason ? <p lang={translation ? undefined : "en"}>{reason}</p> : null;
}

export default function ExternalConnections({ result, requestsByState, loading, needsReview }) {
  const { t, i18n } = useTranslation();
  const domains = groupConnections(result, requestsByState);
  const measured = Array.isArray(result?.observations) || Object.values(requestsByState).some(Array.isArray);
  const completeComparison = scenarioOrder.every(state => Array.isArray(requestsByState[state]));
  const serviceContacts = getServiceContacts(domains);
  const listFormatter = new Intl.ListFormat(i18n.resolvedLanguage);
  const beforeOnly = domains.every(domain => domain.stages.size === 1 &&
    domain.stages.has("BeforeConsent") && requestCount(domain.stages.get("BeforeConsent")) > 0);

  return (
    <section className="tracking-domain-review" aria-label={t("external.title")}>
      <h3>{t("external.title")}</h3>
      {serviceContacts.length > 0 && (
        <ul className="external-service-contacts" aria-label={t("external.services")}>
          {serviceContacts.map(([service, states]) => {
            const onlyAfterYes = completeComparison && states.size === 1 && states.has("Accepted");
            const when = listFormatter.format(scenarioOrder.filter(state => states.has(state))
              .map(state => t(`external.when.${state}`)));

            return (
              <li key={service}>
                {onlyAfterYes ? t("external.serviceOnlyYes", { service }) : t("external.serviceContacted", { service, when })}
              </li>
            );
          })}
        </ul>
      )}
      {domains.length === 0 ? (
        <p>{t(loading ? "external.loading" : measured ? "external.none" : "external.unavailable")}</p>
      ) : (
        <details>
          <summary>{t(beforeOnly ? "external.before" : "external.all", { count: domains.length })}</summary>
          {needsReview && <p>{t("external.reviewNote")}</p>}
          <ul className="external-domain-list">
            {domains.map(domain => (
              <li key={domain.name}>
                <details open={domain.reviewFirst || undefined}>
                  <summary>
                    <span>{domain.name}</span>
                    {domain.service && <> · <strong>{domain.service}</strong></>}
                    {domain.reviewFirst && <span className="network-review-badge">{t("external.reviewFirst")}</span>}
                  </summary>
                  {[...domain.stages].map(([state, stage]) => {
                    const count = requestCount(stage);
                    return (
                      <div className="external-stage" key={state}>
                        <p>
                          <ConsentStateBadge consentState={state} />
                          {" "}{count > 0 ? t("external.requests", { count }) : t("external.cookieOnly")}
                        </p>
                        {stage.assessments.size > 0 && (
                          <ul>
                            {[...stage.assessments].sort(([, a], [, b]) =>
                              Number(b.reviewFirst) - Number(a.reviewFirst)).map(([key, assessment]) => (
                              <li key={key}>
                                <strong>{t(`external.kind.${assessment.kind}`, { defaultValue: assessment.label })}</strong>
                                {assessment.path && <> · <code>{assessment.path}</code></>}
                                <RequestReason assessment={assessment} />
                              </li>
                            ))}
                          </ul>
                        )}
                      </div>
                    );
                  })}
                </details>
              </li>
            ))}
          </ul>
        </details>
      )}
    </section>
  );
}
