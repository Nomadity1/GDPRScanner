import { safeFormUrl } from "./formPresentation";

export function serviceProvidersForForm(form, bookings) {
  return [...new Set(bookings.filter(booking => booking.isExternal === true && booking.providerName?.trim()
    && booking.relatedFormIds?.includes(form.formId)).map(booking => booking.providerName.trim()))];
}

export function serviceForms(destination, forms) {
  const ids = new Set(destination.observations.flatMap(booking => booking.relatedFormIds ?? []));
  return forms.filter(form => !form.isStandalone && ids.has(form.formId));
}

export function serviceInspection(destination, forms) {
  const readForms = serviceForms(destination, forms).filter(form => form.fieldObservations?.length > 0);
  if (!destination.observations.some(booking => booking.inspectionStatus === "FieldsRead") || readForms.length === 0) return "NotInspected";
  return readForms.every(form => form.privacyInformationCheckCompleted === true) ? "CurrentStep" : "FieldsRead";
}

export function serviceSolution(observations) {
  const embedded = observations.some(booking => booking.kind === "Embedded");
  const link = observations.some(booking => booking.kind !== "Embedded");
  return embedded && link ? "Mixed" : embedded ? "Embedded" : "Link";
}

export function externalFormPurposes(observations) {
  const known = [...new Set(observations.map(observation => observation.purpose))]
    .filter(purpose => ["Booking", "Ordering"].includes(purpose));
  return known.length > 0 ? known : ["Unknown"];
}

// Counts services, while retaining each observed destination and its raw evidence.
export function groupExternalFormServices(bookings, forms = []) {
  const services = new Map();
  const unresolved = [];
  const otherRoutes = [];
  for (const booking of bookings) {
    const url = safeFormUrl(booking.targetUrl);
    const provider = booking.providerName?.trim();
    if (!url) { unresolved.push(booking); continue; }
    if (booking.isExternal !== true || !provider) { otherRoutes.push(booking); continue; }
    const key = provider.toLocaleLowerCase("en");
    if (!services.has(key)) services.set(key, { key, provider, destinations: new Map() });
    const service = services.get(key);
    if (!service.destinations.has(url)) service.destinations.set(url, { url, observations: [] });
    service.destinations.get(url).observations.push(booking);
  }
  return {
    services: [...services.values()].map(service => {
      const destinations = [...service.destinations.values()];
      const inspections = destinations.map(destination => serviceInspection(destination, forms));
      const anyRead = inspections.some(value => value !== "NotInspected");
      return {
        ...service,
        destinations,
        purposes: externalFormPurposes(destinations.flatMap(destination => destination.observations)),
        solution: serviceSolution(destinations.flatMap(destination => destination.observations)),
        inspection: inspections.every(value => value === "CurrentStep") ? "CurrentStep"
          : anyRead && inspections.some(value => value === "NotInspected") ? "Partial"
          : anyRead ? "FieldsRead" : "NotInspected",
      };
    }),
    unresolved,
    otherRoutes,
  };
}

export function groupExternalFormRoutes(bookings) {
  const destinations = new Map();
  for (const booking of bookings) {
    const url = safeFormUrl(booking.targetUrl);
    const key = url || booking.id;
    if (!destinations.has(key)) destinations.set(key, { url, observations: [] });
    destinations.get(key).observations.push(booking);
  }
  return [...destinations.values()];
}
