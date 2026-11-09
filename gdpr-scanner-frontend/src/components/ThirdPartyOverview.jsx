import ConsentStateBadge from "./ConsentStateBadge";
import "./ThirdPartyOverview.css";

/** Displays saved observations. Service labels are supplied by the backend registry;
 * the frontend never guesses a service from the domain name. */
export default function ThirdPartyOverview({ result }) {
  const observations = result.observations;
  const services = new Map();
  const unknown = [];
  for (const observation of observations ?? []) {
    if (observation.serviceName == null) {
      unknown.push(observation);
    } else {
      const service = services.get(observation.serviceName) ?? {
        name: observation.serviceName, category: observation.serviceCategory, observations: [],
      };
      service.observations.push(observation);
      services.set(service.name, service);
    }
  }

  return (
    <section className="result-group third-party-overview" aria-label="Third-party overview">
      <header className="result-group-heading"><h2>Third-party overview</h2></header>
      {observations === null ? (
        <p>No third-party summary is available for this scan.</p>
      ) : (
        <>
          <dl className="third-party-totals">
            <div><dt>Third-party domains</dt><dd>{result.thirdPartyDomainCount}</dd></div>
            <div><dt>Identified services</dt><dd>{result.knownServiceCount}</dd></div>
          </dl>
          <p className="third-party-note">
            Each domain is counted once in the total, even when it appears in several consent scenarios.
            Only successfully collected measurements are included.
          </p>
          {observations.length === 0 ? (
            <p>No third-party domains were observed in the collected measurements.</p>
          ) : (
            <>
              <p className="third-party-note">
                Observations include cookies and grouped network requests. Requests include repeated calls.
              </p>
              <div className="third-party-known">
                <h3>Identified services</h3>
                {services.size === 0 && <p>No services were identified.</p>}
                {[...services.values()].sort((a, b) => a.name.localeCompare(b.name)).map(service => (
                  <article className="third-party-service" key={service.name}>
                    <div className="third-party-service-heading">
                      <h4>{service.name}</h4>
                      {service.category && <span>{service.category}</span>}
                    </div>
                    <DomainMeasurements observations={service.observations} title={`${service.name} domains and measurements`} />
                  </article>
                ))}
              </div>
              <div className="third-party-unknown">
                <h3>Domains without an identified service</h3>
                {unknown.length === 0 ? (
                  <p>All observed domains have an identified service.</p>
                ) : (
                  <>
                    <p>These domains were observed, but their service could not be identified.</p>
                    <DomainMeasurements observations={unknown} title="Unidentified domains and measurements" />
                  </>
                )}
              </div>
            </>
          )}
        </>
      )}
    </section>
  );
}

function DomainMeasurements({ observations, title }) {
  const domains = new Set(observations.map(item => item.domain.toLowerCase())).size;
  return (
    <details className="third-party-details">
      <summary>View domains and measurements ({domains} {domains === 1 ? "domain" : "domains"})</summary>
      <div className="third-party-table-scroll" role="region" aria-label={title} tabIndex={0}>
        <table role="table">
          <caption>{title}</caption>
          <thead><tr><th scope="col">Domain</th><th scope="col">Consent scenario</th><th scope="col">Observations</th><th scope="col">Requests</th></tr></thead>
          <tbody>
            {observations.map(item => (
              <tr key={item.id}>
                <th scope="row">{item.domain}</th>
                <td data-label="Consent scenario"><ConsentStateBadge consentState={item.consentState} /></td>
                <td data-label="Observations">{item.observationCount}</td>
                <td data-label="Requests">{item.requestCount}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </details>
  );
}
