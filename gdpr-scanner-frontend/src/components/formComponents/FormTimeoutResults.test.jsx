import { act, render, screen } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getFormObservations } from "../../api/scanApi";
import { changeReportLanguage } from "../../i18n";
import FormObservationsLoader from "./FormObservationsLoader";

vi.mock("../../api/scanApi");
beforeEach(() => vi.resetAllMocks());

test.each(["sv", "en"].flatMap(language => ["TimedOut", "Failed", "NotAttempted"].map(status => [language, status])))(
  "does not report absent forms for an unfinished check in %s (%s)", async (language, status) => {
    await changeReportLanguage(language);
    getFormObservations.mockResolvedValue({
      status,
      observations: [{ formId: "partial", pageUrl: "https://example.com", fieldObservations: [] }],
      findings: [],
    });
    render(<FormObservationsLoader scanId="incomplete" />);
    const text = language === "sv" ? "Formulärkontrollen kunde inte slutföras." : "The form check could not be completed.";
    expect(await screen.findByText(text)).toBeVisible();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
    expect(screen.queryByText(language === "sv" ? "Inga formulär hittades." : "No forms were observed.")).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(screen.getByRole("heading", { name: language === "sv" ? "Formulär" : "Forms" })).toBeVisible();
  }
);

test("keeps the timeout explanation when switching languages without fetching again", async () => {
  getFormObservations.mockResolvedValue({ status: "TimedOut", observations: [], findings: [] });
  render(<FormObservationsLoader scanId="timeout" />);
  expect(await screen.findByText("The form check could not be completed.")).toBeVisible();
  await act(() => changeReportLanguage("sv"));
  expect(screen.getByText("Formulärkontrollen kunde inte slutföras.")).toBeVisible();
  expect(screen.getByText("Sökningen nådde sin egen tidsgräns. Resultaten för cookies, externa anslutningar och integritetspolicy visas ändå.")).toBeVisible();
  expect(getFormObservations).toHaveBeenCalledTimes(1);
});
