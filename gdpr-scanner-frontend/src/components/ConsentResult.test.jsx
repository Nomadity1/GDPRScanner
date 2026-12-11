import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import { changeReportLanguage } from "../i18n";
import ConsentResult from "./ConsentResult";

test.each([
  [true, true], [true, false], [false, true], [false, false],
])("shows detected banner and control availability (%s, %s)", (accept, reject) => {
  render(<ConsentResult consent={{ detectionStatus: "Detected", acceptControlDetected: accept, rejectControlDetected: reject }} />);
  const table = within(screen.getByRole("table", { name: "Cookie banner" }));
  expect(within(table.getByRole("row", { name: /Cookie banner found/ })).getByText("Found")).toBeVisible();
  const acceptStatus = within(table.getByRole("row", { name: /Option to accept/ }));
  const rejectStatus = within(table.getByRole("row", { name: /Option to reject/ }));
  expect(acceptStatus.getByText(accept ? "Found" : "Not found")).toBeVisible();
  expect(rejectStatus.getByText(reject ? "Found" : "Not found")).toBeVisible();
  expect(acceptStatus.getByText(accept ? "✓" : "✕")).toHaveAttribute("aria-hidden", "true");
  expect(rejectStatus.getByText(reject ? "✓" : "✕")).toHaveAttribute("aria-hidden", "true");
  // These labels describe evidence; they are not buttons for changing website consent.
  expect(table.queryByRole("button")).not.toBeInTheDocument();
});

test("distinguishes missing data from a search that detected no banner", () => {
  const { rerender } = render(<ConsentResult consent={null} />);
  expect(screen.getByText("Result unavailable")).toBeVisible();
  rerender(<ConsentResult consent={{ detectionStatus: "NotDetected" }} />);
  expect(screen.getByText("Not found")).toBeVisible();
  expect(within(screen.getByRole("row", { name: /Option to accept/ })).getByText("Not assessed")).toBeVisible();
  expect(screen.queryByRole("alert")).not.toBeInTheDocument();
});

test.each([null, "", "   ", "Consent check timed out."])("shows failure without claiming the banner is absent (%s)", (errorMessage) => {
  render(<ConsentResult consent={{ detectionStatus: "Failed", errorMessage }} />);
  expect(screen.getByRole("alert")).toHaveTextContent("Could not check");
  expect(within(screen.getByRole("row", { name: /Option to accept/ })).getByText("Not assessed")).toBeVisible();
  expect(screen.queryByText("Not found")).not.toBeInTheDocument();
  if (errorMessage?.trim()) {
    expect(screen.getByText(errorMessage)).not.toBeVisible();
    fireEvent.click(screen.getByText("Show error details"));
    expect(screen.getByText(errorMessage)).toBeVisible();
  } else {
    expect(screen.queryByText("Show error details")).not.toBeInTheDocument();
  }
});

test.each(["sv", "en"])("explains an undetected banner without claiming the check failed in %s", async language => {
  await changeReportLanguage(language);
  const { rerender } = render(<ConsentResult consent={{ detectionStatus: "NotDetected" }} />);
  const explanation = language === "sv"
    ? "Skannern hittade ingen cookiebanner. Det betyder inte att webbplatsen saknar cookies. Cookies som skannern observerade visas i Cookies-tabellen. Utan en identifierad banner kan dess knappar och text inte bedömas."
    : "The scanner did not find a cookie banner. This does not mean the website has no cookies. Cookies observed by the scanner are shown in the Cookies table. Without an identified banner, its controls and text cannot be assessed.";
  expect(screen.getByText(explanation)).toBeVisible();
  expect(within(screen.getByRole("row", { name: language === "sv" ? /Möjlighet att acceptera/ : /Option to accept/ }))
    .getByText(language === "sv" ? "Inte bedömt" : "Not assessed")).toBeVisible();
  for (const props of [
    { consent: { detectionStatus: "Detected" } },
    { consent: { detectionStatus: "Failed" } },
    { consent: null },
    { consent: { detectionStatus: "NotDetected" }, requestError: "Unavailable" },
    { consent: { detectionStatus: "NotDetected" }, loading: true },
  ]) {
    rerender(<ConsentResult {...props} />);
    expect(screen.queryByText(explanation)).not.toBeInTheDocument();
  }
});

test("handles an unknown status without presenting it as a detection result", () => {
  render(<ConsentResult consent={{ detectionStatus: "Unexpected" }} />);
  expect(screen.getByText("Unknown status")).toBeVisible();
  expect(within(screen.getByRole("row", { name: /Option to accept/ })).getByText("Not assessed")).toBeVisible();
});

test.each(["sv", "en"])("distinguishes passive wording from control availability in %s", async language => {
  await changeReportLanguage(language);
  const consent = { detectionStatus: "Detected", acceptControlDetected: true,
    rejectControlDetected: false, passiveConsentWordingDetected: false };
  const { rerender } = render(<ConsentResult consent={consent} />);
  const row = () => within(screen.getByRole("row", {
    name: language === "sv" ? /Bannertext antyder samtycke/ : /Banner text suggests consent/,
  }));
  const absentLabel = language === "sv" ? "Ingen sådan formulering hittades" : "No such wording found";
  const absentBadge = row().getByText(absentLabel).closest(".consent-table-status");
  expect(absentBadge).toHaveAttribute("data-control", "passive");
  expect(absentBadge).toHaveAttribute("data-state", "NotDetected");
  expect(absentBadge.querySelector(".consent-control-icon")).toBeNull();

  // Other rows retain the existing check/cross and detection semantics.
  const acceptRow = within(screen.getByRole("row", { name: language === "sv" ? /Möjlighet att acceptera/ : /Option to accept/ }));
  const rejectRow = within(screen.getByRole("row", { name: language === "sv" ? /Möjlighet att avvisa/ : /Option to reject/ }));
  expect(acceptRow.getByText("✓")).toBeVisible();
  expect(rejectRow.getByText("✕")).toBeVisible();

  rerender(<ConsentResult consent={{ ...consent, passiveConsentWordingDetected: true,
    passiveConsentWordingText: "By continuing you agree." }} />);
  const foundBadge = row().getByText(language === "sv" ? "Formulering hittades" : "Wording found").closest(".consent-table-status");
  expect(foundBadge).toHaveAttribute("data-state", "Detected");
  expect(within(foundBadge).getByText("⚠")).toHaveAttribute("aria-hidden", "true");
  expect(row().getByText(language === "sv" ? "Granska formuleringen" : "Review the wording")).toBeVisible();
  expect(row().queryByText("✓")).not.toBeInTheDocument();
  expect(row().getByText("By continuing you agree.")).not.toBeVisible();
  fireEvent.click(row().getByText(language === "sv" ? "Läs bannertexten" : "Read the banner text"));
  expect(row().getByText("By continuing you agree.")).toBeVisible();

  rerender(<ConsentResult consent={{ detectionStatus: "NotDetected" }} />);
  expect(row().getByText(language === "sv" ? "Inte bedömt" : "Not assessed")).toBeVisible();
  expect(row().queryByText(absentLabel)).not.toBeInTheDocument();
  expect(row().queryByText("⚠")).not.toBeInTheDocument();
});

test("shows whether rejection through settings could be confirmed", () => {
  const consent = { detectionStatus: "Detected", rejectControlDetected: false, settingsControlDetected: true };
  const { rerender } = render(<ConsentResult consent={consent} reject={{ status: "SettingsUnsupported" }} />);
  expect(within(screen.getByRole("row", { name: /Option to reject/ })).getByText("Could not confirm")).toBeVisible();

  rerender(<ConsentResult consent={consent} reject={{ status: "Completed", rejectionMethod: "SettingsFlow" }} />);
  expect(within(screen.getByRole("row", { name: /Option to reject/ })).getByText("Found")).toBeVisible();
});
