import { act, render, screen } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getConsentComparisonFindings } from "../api/scanApi";
import ConsentFindings from "./ConsentFindings";

vi.mock("../api/scanApi");
beforeEach(() => vi.resetAllMocks());

test("loads and displays consent findings for the scan", async () => {
  getConsentComparisonFindings.mockResolvedValue([
    {
      ruleId: "CONSENT-COOKIE-001",
      title: "Cookies remain after consent rejection",
      description: "Review these cookies.",
      type: "PotentialIssue",
      supportingObservationIds: ["cookie-1"],
    },
  ]);

  render(<ConsentFindings scanId="one" />);

  expect(screen.getByRole("status")).toHaveTextContent(
    "Loading consent findings...",
  );
  expect(
    await screen.findByText("Cookies remain after consent rejection"),
  ).toBeInTheDocument();
  expect(getConsentComparisonFindings).toHaveBeenCalledWith(
    "one",
    expect.any(AbortSignal),
  );
  expect(screen.getByText("cookie-1")).toBeInTheDocument();
});

test("shows the empty message only after the API returns no findings", async () => {
  getConsentComparisonFindings.mockResolvedValue([]);

  render(<ConsentFindings scanId="one" />);

  expect(
    await screen.findByText("No consent-related findings were returned."),
  ).toBeInTheDocument();
});

test("shows an API error rather than an empty result", async () => {
  getConsentComparisonFindings.mockRejectedValue(
    new Error("Could not load consent findings."),
  );

  render(<ConsentFindings scanId="one" />);

  expect(await screen.findByRole("alert")).toHaveTextContent(
    "Could not load consent findings.",
  );
  expect(
    screen.queryByText("No consent-related findings were returned."),
  ).not.toBeInTheDocument();
});

test("aborts obsolete requests and ignores late responses", async () => {
  let resolveFirst;
  getConsentComparisonFindings
    .mockReturnValueOnce(new Promise((resolve) => { resolveFirst = resolve; }))
    .mockResolvedValueOnce([]);

  const { rerender } = render(<ConsentFindings scanId="one" />);
  const firstSignal = getConsentComparisonFindings.mock.calls[0][1];
  rerender(<ConsentFindings scanId="two" />);

  expect(firstSignal.aborted).toBe(true);
  expect(
    await screen.findByText("No consent-related findings were returned."),
  ).toBeInTheDocument();
  await act(async () => resolveFirst([
    {
      ruleId: "CONSENT-COOKIE-001",
      title: "Stale finding",
      description: "Old scan.",
      type: "PotentialIssue",
      supportingObservationIds: [],
    },
  ]));
  expect(screen.queryByText("Stale finding")).not.toBeInTheDocument();
});
