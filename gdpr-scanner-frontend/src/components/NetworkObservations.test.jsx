import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import NetworkObservations from "./NetworkObservations";

const observations = [
  { id: "1", domain: "example.com", resourceType: "stylesheet", consentState: "BeforeConsent",
    partyType: "FirstParty", requestUrl: "https://example.com/main.css?version=2", occurrenceCount: 2 },
  { id: "2", domain: "EXAMPLE.com", resourceType: "image", consentState: "BeforeConsent", partyType: "FirstParty" },
  { id: "3", domain: "cdn.example.com", resourceType: "script", consentState: "BeforeConsent",
    partyType: "ThirdParty", requestUrl: "https://cdn.example.com/script.js", assessment: { kind: "unknown" } },
  { id: "4", domain: "region1.google-analytics.com", resourceType: "fetch", partyType: "ThirdParty",
    requestUrl: "https://region1.google-analytics.com/g/collect?parameter=value", consentState: "BeforeConsent",
    assessment: { kind: "analytics", reasonCode: "googleAnalyticsCollection" } },
];

test("counts real occurrences, groups domains, and hides the full URL until a request is opened", () => {
  render(<NetworkObservations observations={observations} />);

  expect(screen.getByRole("heading", { name: "Network requests — Before consent" })).toBeVisible();
  expect(screen.getByText("5 requests · 3 domains · 2 external domains")).toBeVisible();
  expect(screen.queryByRole("heading", { name: "Requests to review" })).not.toBeInTheDocument();
  expect(screen.queryByRole("heading", { name: "Other external domains" })).not.toBeInTheDocument();
  expect(screen.getAllByText("cdn.example.com · 1 request")).toHaveLength(1);
  expect(screen.getAllByText("region1.google-analytics.com · 1 request")).toHaveLength(1);

  const all = screen.getByText("View all network requests (5)");
  const domains = within(all.closest("details"));
  const firstParty = domains.getByText("example.com · 3 requests");
  expect(firstParty).not.toBeVisible();
  fireEvent.click(all);
  expect(firstParty).toBeVisible();
  fireEvent.click(firstParty);

  const domain = within(firstParty.closest("details"));
  expect(domain.getByText("3 requests in total")).toBeVisible();
  expect(domain.getByRole("list", { name: "Requests by resource type" })).toHaveTextContent("Stylesheet · 2");
  const requestSummary = domain.getByText("/main.css", { selector: "summary code" }).closest("summary");
  const fullUrl = domain.getByDisplayValue("https://example.com/main.css?version=2");
  expect(requestSummary).not.toBeVisible();
  fireEvent.click(domain.getByText("View individual requests (3)"));
  expect(requestSummary).toBeVisible();
  expect(domain.queryByText("Before consent")).not.toBeInTheDocument();
  expect(fullUrl).not.toBeVisible();

  fireEvent.click(requestSummary);
  expect(within(requestSummary.parentElement).getByText("Stylesheet · First party")).toBeVisible();
  expect(domain.getAllByText("/main.css")).toHaveLength(1);
  expect(fullUrl).not.toBeVisible();
  fireEvent.click(domain.getByText("Full URL"));
  expect(fullUrl).toBeVisible();
  expect(fullUrl).toHaveAttribute("type", "text");
  expect(fullUrl).toHaveAttribute("readonly");
});

test("shortens long paths and copies the original URL", async () => {
  const path = `/ik/${"prefix".repeat(15)}.js`;
  const url = `https://cdn.example.com${path}?version=2`;
  const writeText = vi.fn().mockResolvedValue(undefined);
  const browser = Object.create(navigator, { clipboard: { value: { writeText } } });
  vi.stubGlobal("navigator", browser);

  try {
    render(<NetworkObservations observations={[{ ...observations[2], requestUrl: url }]} />);
    const all = screen.getByText("View all network requests (1)");
    fireEvent.click(all);
    const group = within(all.closest("details"));
    fireEvent.click(group.getByText("cdn.example.com · 1 request"));
    fireEvent.click(group.getByText("View individual requests (1)"));

    const pathPreview = group.getByText(/^\/ik\/prefix/, { selector: "summary code" });
    expect(pathPreview).toHaveTextContent("…");
    expect(group.getByDisplayValue(path)).not.toBeVisible();
    fireEvent.click(pathPreview.closest("summary"));

    expect(group.getByDisplayValue(path)).toBeVisible();
    expect(group.getByDisplayValue(url)).not.toBeVisible();
    expect(pathPreview.textContent.length).toBeLessThan(32);
    fireEvent.click(group.getByRole("button", { name: "Copy path" }));
    expect(writeText).toHaveBeenCalledWith(path);
    expect(await group.findByText("Path copied.")).toBeVisible();
    fireEvent.click(group.getByRole("button", { name: "Copy full URL" }));
    expect(writeText).toHaveBeenCalledWith(url);
    expect(await group.findByText("URL copied.")).toBeVisible();
  } finally {
    vi.unstubAllGlobals();
  }
});

test.each(["BeforeConsent", "Rejected", "Accepted"])(
  "shows each domain once and retains all its requests in %s",
  scenario => {
    const requests = [
      { id: "consent", domain: "consent.cookiebot.com", resourceType: "script",
        partyType: "ThirdParty", consentState: scenario, requestUrl: "https://consent.cookiebot.com/uc.js",
        assessment: { kind: "consentManagement", reasonCode: "cookiebotScript" } },
      { id: "unknown", domain: "consent.cookiebot.com", resourceType: "fetch",
        partyType: "ThirdParty", consentState: scenario, requestUrl: "https://consent.cookiebot.com/logconsent.ashx",
        assessment: { kind: "unknown" } },
    ];
    render(<NetworkObservations observations={requests} scenario={scenario} />);

    expect(screen.getByText("2 requests · 1 domain · 1 external domain")).toBeVisible();
    expect(screen.queryByRole("heading", { name: "Requests to review" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Other external domains" })).not.toBeInTheDocument();
    expect(screen.getAllByText("consent.cookiebot.com · 2 requests")).toHaveLength(1);
    const domainSummary = screen.getByText("consent.cookiebot.com · 2 requests");
    expect(domainSummary).not.toBeVisible();
    fireEvent.click(screen.getByText("View all network requests (2)"));
    expect(domainSummary).toBeVisible();
    fireEvent.click(domainSummary);
    const domain = within(domainSummary.closest("details"));
    expect(domain.getByText("Script · 1")).toBeVisible();
    expect(domain.getByText("Fetch · 1")).toBeVisible();
    fireEvent.click(domain.getByText("View individual requests (2)"));
    expect(domain.getByText("/uc.js", { selector: "summary code" })).toBeVisible();
    const request = domain.getByText("/logconsent.ashx", { selector: "summary code" });
    expect(request).toBeVisible();
    fireEvent.click(request.closest("summary"));
    expect(domain.getByText("Fetch · Third party")).toBeVisible();
  },
);

test("shows zero counts and an empty message without an expandable empty list", () => {
  const { container } = render(<NetworkObservations observations={[]} />);
  expect(screen.getByText("0 requests · 0 domains · 0 external domains")).toBeVisible();
  expect(screen.getByText("No network requests were observed.")).toBeInTheDocument();
  expect(container.querySelector("details")).toBeNull();
});
