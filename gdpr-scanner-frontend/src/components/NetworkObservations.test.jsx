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
  const review = screen.getByRole("heading", { name: "Requests to review" }).parentElement;
  expect(within(review).getByText("Google Analytics ·")).toBeVisible();
  const analyticsDomain = within(review).getByText("region1.google-analytics.com");
  expect(analyticsDomain).toBeVisible();
  fireEvent.click(analyticsDomain.closest("summary"));
  expect(within(review).getByText("region1.google-analytics.com/g/collect")).toBeVisible();
  expect(within(review).getByDisplayValue("https://region1.google-analytics.com/g/collect?parameter=value")).not.toBeVisible();
  expect(within(review).getByText("Observed before the choice · 1 request")).toBeVisible();
  const other = screen.getByRole("heading", { name: "Other external domains" }).parentElement;
  const cdn = within(other).getByText("cdn.example.com · 1 request");
  expect(cdn).toBeVisible();
  fireEvent.click(cdn);
  const cdnDetails = within(cdn.closest("details"));
  expect(cdnDetails.getByText("Script · 1")).toBeVisible();
  const cdnPath = cdnDetails.getByText("/script.js", { selector: "summary code" });
  expect(cdnPath).not.toBeVisible();
  fireEvent.click(cdnDetails.getByText("View individual requests (1)"));
  expect(cdnPath).toBeVisible();
  fireEvent.click(cdnPath.closest("summary"));
  const cdnRequest = within(cdnPath.closest("details"));
  expect(cdnRequest.getByText("Script")).toBeVisible();
  expect(cdnRequest.queryByText(/Third party/i)).not.toBeInTheDocument();
  expect(within(review).queryByText("example.com · 3 requests")).not.toBeInTheDocument();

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
    const other = screen.getByRole("heading", { name: "Other external domains" }).parentElement;
    const group = within(other);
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

test("does not flag observed analytics or unknown requests after Yes while preserving full details", () => {
  render(<NetworkObservations observations={observations} scenario="Accepted" />);
  expect(screen.queryByRole("heading", { name: "Requests to review" })).not.toBeInTheDocument();
  expect(screen.getByText("View all network requests (5)")).toBeVisible();
});

test("shows zero counts and an empty message without an expandable empty list", () => {
  const { container } = render(<NetworkObservations observations={[]} />);
  expect(screen.getByText("0 requests · 0 domains · 0 external domains")).toBeVisible();
  expect(screen.getByText("No network requests were observed.")).toBeInTheDocument();
  expect(container.querySelector("details")).toBeNull();
});
