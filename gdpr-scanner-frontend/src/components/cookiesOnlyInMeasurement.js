// Match backend ConsentObservationIdentity.CookieKey: name, normalized domain and path.
function cookieKey(cookie) {
  if (typeof cookie?.name !== "string" || typeof cookie.domain !== "string" || typeof cookie.path !== "string") return null;
  return JSON.stringify([cookie.name, cookie.domain.replace(/^\.+/, "").toLowerCase(), cookie.path]);
}

export function cookiesOnlyInMeasurement(before, reject, accept, scenario) {
  if (!Array.isArray(before) || ![reject, accept].every(result =>
    result?.status === "Completed" && result.comparison != null && Array.isArray(result.cookies))) return null;
  const lists = [before, reject.cookies, accept.cookies];
  if (lists.some(list => list.some(cookie => cookieKey(cookie) === null))) return null;
  const currentIndex = { Rejected: 1, Accepted: 2 }[scenario];
  if (currentIndex === undefined) return null;
  const otherKeys = new Set(lists.filter((_, index) => index !== currentIndex).flat().map(cookieKey));
  return [...new Map(lists[currentIndex].filter(cookie => !otherKeys.has(cookieKey(cookie)))
    .map(cookie => [cookieKey(cookie), cookie])).values()];
}
