import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import { changeReportLanguage } from "../../i18n";
import FormObservations from "./FormObservations";
import FormObservationsLoader from "./FormObservationsLoader";
import { getFormObservations } from "../../api/scanApi";

vi.mock("../../api/scanApi");

const link = {
  id: "link", purpose: "Booking", label: "Boka tid", kind: "Link", providerName: "Bokadirekt",
  elementTag: "a", targetSource: "href",
  targetUrl: "https://www.bokadirekt.se/places/one", sourcePageUrl: "https://example.com/",
  isExternal: true, inspectionStatus: "LinkOnly", relatedFormIds: [],
};
const control = { id: "control", kind: "Control", label: "Boka bord", inspectionStatus: "InteractionRequired" };
const embedded = {
  formId: "form", isEmbedded: true, frameUrl: link.targetUrl, pageUrl: link.sourcePageUrl,
  privacyInformationCheckCompleted: true, privacyLinkFound: true,
  fieldObservations: [{ formFieldId: "email", category: "Email", fieldType: "email", isRequired: true }],
};
const readWidget = { ...link, id: "widget", kind: "Embedded", inspectionStatus: "FieldsRead", relatedFormIds: ["form"] };

test("counts one service for multiple destinations and keeps every observed route as technical evidence", () => {
  const second = { ...link, id: "second", label: "Boka salong två", targetUrl: "https://www.bokadirekt.se/places/two" };
  const button = { ...link, id: "button", label: "Boka salong ett", elementTag: "button", targetSource: "data-booking-url" };
  render(<FormObservations externalServices={[link, button, second, control]} />);
  expect(screen.getByRole("button", { name: "Show Forms found (0)" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Show External form services (1)" })).toHaveAttribute("aria-pressed", "true");
  const table = screen.getByRole("table", { name: "External form services" });
  expect(within(table).getAllByRole("row")).toHaveLength(2);
  expect(within(table).getByText("2 destinations")).toBeVisible();
  const service = within(table).getByRole("button", { name: "Bokadirekt" });
  service.focus();
  expect(service).toHaveFocus();
  fireEvent.click(service);
  const detail = screen.getByRole("region", { name: "Bokadirekt" });
  expect(detail.closest("tr").previousElementSibling).toBe(service.closest("tr"));
  expect(detail.closest("td")).toHaveAttribute("colspan", "3");
  expect(within(detail).getAllByRole("link", { name: /Open service:/ })).toHaveLength(2);
  expect(within(detail).getByRole("heading", { name: "Boka salong två" })).toBeVisible();
  const evidence = within(detail).getAllByText("Show technical evidence");
  fireEvent.click(evidence[0]);
  expect(within(detail).getByText("Boka salong ett")).toBeVisible();
  expect(within(detail).getByText("data-booking-url")).toBeVisible();
  expect(within(table).queryByText("Boka bord")).not.toBeInTheDocument();
  fireEvent.click(service);
  expect(screen.queryByRole("region", { name: "Bokadirekt" })).not.toBeInTheDocument();
});

test.each(["sv", "en"])("reports a titleless TheFork module and an unresolved pickup control separately in %s", async language => {
  await changeReportLanguage(language);
  const booking = {
    ...link, id: "thefork", kind: "Embedded", label: null, elementTag: "iframe", targetSource: "frame",
    providerName: "TheFork", targetUrl: "https://module.lafourchette.com/sv_SE/module/200027-e4b5e",
    inspectionStatus: "Unavailable", sourcePageUrl: "https://restaurant.example/boka-bord/",
  };
  const pickup = {
    ...control, purpose: "Ordering", label: "Beställ för avhämtning", elementTag: "span",
    sourcePageUrl: "https://restaurant.example/", isExternal: false, purposeSource: "ElementContext",
  };
  render(<FormObservations observations={[{ ...embedded, formId: "contact", isEmbedded: false,
    identification: { purpose: "Contact" } }]} externalServices={[booking, pickup]} />);
  expect(screen.getByRole("button", { name: language === "sv" ? "Visa Hittade formulär (1)" : "Show Forms found (1)" })).toBeVisible();
  expect(screen.getByRole("button", { name: language === "sv" ? "Visa Formulärfält (1)" : "Show Form fields (1)" })).toBeVisible();
  const externalCard = screen.getByRole("button", { name: language === "sv"
    ? "Visa Externa formulärtjänster (1)" : "Show External form services (1)" });
  fireEvent.click(externalCard);
  expect(screen.getByText(language === "sv" ? "Inte granskad" : "Not inspected")).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "TheFork" }));
  expect(screen.getByRole("link", { name: language === "sv" ? "Öppna tjänsten: Destination 1" : "Open service: Destination 1" }))
    .toHaveAttribute("href", booking.targetUrl);
  const unresolved = screen.getByText(language === "sv"
    ? "Möjliga formulärvägar – destination ej fastställd" : "Possible form routes – destination not established");
  fireEvent.click(unresolved);
  const pickupDetails = within(unresolved.closest("details"));
  expect(pickupDetails.getByRole("heading", { name: "Beställ för avhämtning" })).toBeVisible();
  expect(pickupDetails.getByText(language === "sv" ? "Matbeställning" : "Food ordering")).toBeVisible();
  expect(pickupDetails.queryByRole("link", { name: /Öppna tjänsten|Open service/ })).not.toBeInTheDocument();
  expect(pickupDetails.getByText(language === "sv"
    ? "Flödet verkar öppnas via en knapp. Skannern trycker inte på knappen, så måladressen och eventuella formulär behöver kontrolleras manuellt."
    : "The flow appears to open through a button. The scanner does not press the button, so the destination and any forms need manual review.")).toBeVisible();
  fireEvent.click(pickupDetails.getByText(language === "sv" ? "Visa tekniskt underlag" : "Show technical evidence"));
  expect(pickupDetails.getByText("span")).toBeVisible();
});

test("different services have separate rows and only one service detail is open", () => {
  const tableBooking = { ...link, id: "table", providerName: "BokaBord", targetUrl: "https://app.bokabord.se/reservation/?hash=two" };
  render(<FormObservations externalServices={[link, tableBooking]} />);
  expect(screen.getByRole("button", { name: "Show External form services (2)" })).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Bokadirekt" }));
  fireEvent.click(screen.getByRole("button", { name: "BokaBord" }));
  expect(screen.getByRole("button", { name: "Bokadirekt" })).toHaveAttribute("aria-expanded", "false");
  expect(screen.queryByRole("region", { name: "Bokadirekt" })).not.toBeInTheDocument();
  expect(screen.getByRole("region", { name: "BokaBord" })).toBeVisible();
});

test("native booking and contact forms remain together in the existing forms overview", () => {
  const booking = { ...embedded, isEmbedded: false, identification: { purpose: "Booking" } };
  const contact = { ...embedded, formId: "contact", isEmbedded: false, identification: { purpose: "Contact" } };
  render(<FormObservations observations={[booking, contact]} />);
  expect(screen.getByRole("button", { name: "Show Forms found (2)" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Show Form fields (2)" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Show Likely Booking form (form 1)" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Show Likely Contact form (form 2)" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Show External form services (0)" })).toBeVisible();
});

test("an inspected embedded form is referenced without duplicating its field table in the service view", () => {
  render(<FormObservations observations={[embedded]} externalServices={[readWidget]} />);
  fireEvent.click(screen.getByRole("button", { name: "Show External form services (1)" }));
  expect(screen.getByText("Inspected in the current step")).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Bokadirekt" }));
  expect(screen.getByText(/Later steps in the flow were not inspected/)).toBeVisible();
  expect(screen.queryByRole("table", { name: "Identified fields" })).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "Show form inspection: Form 1" }));
  expect(screen.getByRole("table", { name: "Identified fields" })).toBeVisible();
  expect(screen.getByTitle("Input required")).toHaveTextContent("Yes");
  expect(screen.getByText("External embedded form · Bokadirekt")).toBeVisible();
  expect(screen.getByText(/does not mean the entire flow was inspected/)).toBeVisible();
});

test("mixed inspection states do not imply that every destination was inspected", () => {
  render(<FormObservations observations={[embedded]} externalServices={[readWidget, {
    ...link, id: "other", targetUrl: "https://www.bokadirekt.se/places/unread", label: "Another location",
  }]} />);
  fireEvent.click(screen.getByRole("button", { name: "Show External form services (1)" }));
  expect(screen.getByText("Partially inspected")).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Bokadirekt" }));
  expect(screen.getByText(/form at the service was not inspected/)).toBeVisible();
  expect(screen.getByText(/Later steps in the flow were not inspected/)).toBeVisible();
});

test("unread embedded widgets stay uninspected and do not become actual forms", () => {
  render(<FormObservations externalServices={[{ ...link, kind: "Embedded", inspectionStatus: "Unavailable" }]} />);
  expect(screen.getByRole("button", { name: "Show Forms found (0)" })).toBeVisible();
  expect(screen.getByText("Booking", { exact: true })).toBeVisible();
  expect(screen.getByText("Not inspected")).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Bokadirekt" }));
  expect(screen.getByText(/its content could not be read/)).toBeVisible();
});

test("unresolved routes remain available with a service count of zero and without assigning a known provider", () => {
  render(<FormObservations externalServices={[control]} />);
  expect(screen.getByRole("button", { name: "Show External form services (0)" })).toHaveAttribute("aria-pressed", "true");
  expect(screen.queryByRole("table")).not.toBeInTheDocument();
  const summary = screen.getByText("Possible form routes – destination not established");
  fireEvent.click(summary);
  const detail = summary.closest("details");
  expect(within(detail).getByRole("heading", { name: "Boka bord" })).toBeVisible();
  expect(within(detail).getByText(/do not count as identified external form services/)).toBeVisible();
  expect(within(detail).queryByText("Bokadirekt")).not.toBeInTheDocument();
  expect(within(detail).queryByRole("link")).not.toBeInTheDocument();
});

test("known addresses without an identified external provider are retained outside the service table", () => {
  render(<FormObservations externalServices={[{ ...link, providerName: null, targetUrl: "https://other.example.com/book" }]} />);
  expect(screen.getByRole("button", { name: "Show External form services (0)" })).toBeVisible();
  fireEvent.click(screen.getByText("Other form routes"));
  expect(screen.getByRole("link", { name: "Open service: Boka tid" })).toHaveAttribute("href", "https://other.example.com/book");
  expect(screen.getByText(/not included in the external form service count/)).toBeVisible();
});

test("grouped booking information supports Swedish and English without reloading", async () => {
  await changeReportLanguage("sv");
  render(<FormObservations externalServices={[link]} />);
  expect(screen.getByRole("columnheader", { name: "Tjänst" })).toBeVisible();
  expect(screen.getByRole("columnheader", { name: "Sannolikt syfte" })).toBeVisible();
  expect(screen.getByText("Inte granskad")).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Bokadirekt" }));
  expect(screen.getByText(/Själva formuläret hos tjänsten har inte granskats/)).toBeVisible();
  await act(async () => changeReportLanguage("en"));
  expect(screen.getByText("Not inspected")).toBeVisible();
  expect(screen.getByRole("button", { name: "Bokadirekt" })).toHaveAttribute("aria-expanded", "true");
});

test("unsafe destinations are never clickable or counted as confirmed external services", () => {
  render(<FormObservations externalServices={[{ ...link, targetUrl: "javascript:alert(1)" }]} />);
  expect(screen.getByRole("button", { name: "Show External form services (0)" })).toBeVisible();
  fireEvent.click(screen.getByText("Possible form routes – destination not established"));
  expect(screen.queryByRole("link", { name: /Open service:/ })).not.toBeInTheDocument();
});


test("booking and food ordering share the same summary cards and purpose column", () => {
  const food = { ...link, id: "food", label: "Order food", providerName: "Foodora", purpose: "Ordering",
    targetUrl: "https://www.foodora.se/restaurant/s7py/stockholm-pizza" };
  render(<FormObservations externalServices={[link, food]} />);
  expect(screen.getByRole("button", { name: "Show External form services (2)" })).toBeVisible();
  const table = screen.getByRole("table", { name: "External form services" });
  expect(within(table).getByRole("columnheader", { name: "Likely purpose" })).toBeVisible();
  expect(within(table).getByRole("cell", { name: "Booking", exact: true })).toBeVisible();
  expect(within(table).getByRole("cell", { name: "Food ordering" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Show Forms found (0)" })).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Foodora" }));
  expect(screen.getByRole("link", { name: "Open service: Order food" })).toHaveAttribute("href", food.targetUrl);
  expect(screen.getByText(/form at the service was not inspected/)).toBeVisible();
});

test("one service can retain multiple destinations and purposes without increasing the service count", () => {
  const food = { ...link, id: "food", providerName: "Foodora", purpose: "Ordering",
    targetUrl: "https://www.foodora.se/restaurant/s7py/one" };
  const another = { ...food, id: "other", purpose: "Booking", label: "Another flow",
    targetUrl: "https://www.foodora.se/another-flow" };
  render(<FormObservations externalServices={[food, another]} />);
  expect(screen.getByRole("button", { name: "Show External form services (1)" })).toBeVisible();
  const row = screen.getByRole("button", { name: "Foodora" }).closest("tr");
  expect(row).toHaveTextContent("Food ordering");
  expect(row).toHaveTextContent("Booking");
  expect(row).toHaveTextContent("2 destinations");
  fireEvent.click(screen.getByRole("button", { name: "Foodora" }));
  expect(screen.getAllByRole("link", { name: /Open service:/ })).toHaveLength(2);
});

test("unknown ordering buttons remain available at zero services and do not inherit Foodora", () => {
  render(<FormObservations externalServices={[{ ...control, purpose: "Ordering", label: "Beställ mat" }]} />);
  expect(screen.getByRole("button", { name: "Show External form services (0)" })).toHaveAttribute("aria-pressed", "true");
  fireEvent.click(screen.getByText("Possible form routes – destination not established"));
  expect(screen.getByRole("heading", { name: "Beställ mat" })).toBeVisible();
  expect(screen.getByText("Food ordering", { exact: true })).toBeVisible();
  expect(screen.queryByText("Foodora")).not.toBeInTheDocument();
  expect(screen.queryByRole("link")).not.toBeInTheDocument();
});

test("an explicit unknown purpose is shown without guessing from the provider name", () => {
  render(<FormObservations externalServices={[{ ...link, purpose: "Unknown", providerName: "Foodora" }]} />);
  const row = screen.getByRole("button", { name: "Foodora" }).closest("tr");
  expect(within(row).getByText("Purpose not established")).toBeVisible();
  expect(within(row).queryByText("Food ordering")).not.toBeInTheDocument();
});

test("native ordering forms remain in the shared forms table", () => {
  const order = { ...embedded, isEmbedded: false, identification: { purpose: "Ordering" } };
  render(<FormObservations observations={[order]} />);
  expect(screen.getByRole("button", { name: "Show Forms found (1)" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Show Form fields (1)" })).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Show Likely Ordering form (form 1)" }));
  expect(screen.getByTitle("Input required")).toHaveTextContent("Yes");
});

test("food-ordering purpose and the shared explanations translate in place", async () => {
  await changeReportLanguage("sv");
  render(<FormObservations externalServices={[{ ...link, providerName: "Wolt", purpose: "Ordering",
    targetUrl: "https://wolt.com/sv/swe/stockholm/restaurant/pizza-08" }]} />);
  expect(screen.getByRole("button", { name: "Visa Externa formulärtjänster (1)" })).toBeVisible();
  expect(screen.getByRole("cell", { name: "Matbeställning" })).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Wolt" }));
  expect(screen.getByText(/Själva formuläret hos tjänsten har inte granskats/)).toBeVisible();
  await act(async () => changeReportLanguage("en"));
  expect(screen.getByRole("cell", { name: "Food ordering" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Wolt" })).toHaveAttribute("aria-expanded", "true");
});

test("loader preserves typed ordering evidence and translates legacy booking payloads", async () => {
  getFormObservations.mockResolvedValue({
    status: "Completed", observations: [], findings: [],
    bookingObservations: [
      { ...link, purpose: undefined },
      { ...link, id: "food", providerName: "Foodora", purpose: "Ordering", targetUrl: "https://www.foodora.se/restaurant/id/test" },
    ],
  });
  render(<FormObservationsLoader scanId="mixed-services" />);
  const table = await screen.findByRole("table", { name: "External form services" });
  expect(within(table).getByRole("cell", { name: "Booking", exact: true })).toBeVisible();
  expect(within(table).getByRole("cell", { name: "Food ordering" })).toBeVisible();
});

test("the loader passes booking evidence through when there are no native forms", async () => {
  getFormObservations.mockResolvedValue({ status: "Completed", observations: [], findings: [], bookingObservations: [link] });
  render(<FormObservationsLoader scanId="booking-scan" />);
  expect(await screen.findByRole("table", { name: "External form services" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Bokadirekt" })).toBeVisible();
});
