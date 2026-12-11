# External form flows

The same read-only discovery handles booking and food-ordering routes. It records links,
controls and embedded frames; only actual HTML forms contribute to form/field counts.
It never clicks controls, enters personal data, submits forms or follows external links.

## Identification and extension

- `ExternalFormServiceRegistry` lists consumer hosts, destination path patterns and supported purposes.
  A logo or a provider hostname alone does not establish an ordering/booking route.
- TheFork's legacy `module.lafourchette.com/<locale>/module/<id>` frames are recognized by exact
  host and module path, including frames with no title. An unavailable widget is still an observed
  external service, not an inspected form.
- `ExternalFormServiceSignals` combines destinations, action text and embedded-element context.
  FAQ disclosures, questions, support and policy links are excluded.
- `ExternalFormPurpose` currently supports `Unknown`, `Booking` and `Ordering`.
  Ordering is identified as food ordering only with restaurant destinations or explicit food-ordering evidence.
  A generic “Order online” button without a known destination retains an unknown purpose/provider.
  Pickup actions are food ordering only when food-widget attributes supply the context. Standard
  retail pickup controls retain an unknown purpose.
- Discovery also reads visible controls declared with nonempty `data-glf-cuid` and `data-glf-ruid`,
  including `span` elements. The attributes establish a possible widget flow, not its provider or
  destination. Without an explicit HTTP destination these stay `InteractionRequired` routes,
  are not counted as identified external services and never become synthetic forms.
- Add a provider with exact consumer hosts and evidenced destination patterns. Do not match arbitrary
  suffixes or infer a provider for a control whose destination is unknown. Add negative tests for
  support/corporate pages, bare logos and spoofed hosts as well as positive flow tests.

The initial ordering destination patterns are evidenced by the providers’ consumer pages:
[Foodora restaurant](https://www.foodora.se/restaurant/s7py/stockholm-pizza),
[Wolt restaurant](https://wolt.com/sv/swe/stockholm/restaurant/pizza-08).

Additional observed markup: [Broderstugan booking page](https://broderstugan.se/boka-bord/)
and [pickup controls](https://broderstugan.se/). The pickup embed script at
[EatSmart](https://www.eatsmart.se/embedder/js/ewm2.js) reads these widget attributes;
its default host is not used to invent a per-restaurant destination.
TheFork describes its website widgets in its
[booking management overview](https://www.theforkmanager.com/en/restaurant-booking-management).

## Report and contract

The fourth summary card counts unique identified external providers. Each provider retains its
distinct destinations, purposes and original element evidence. Unresolved and unclassified routes
remain separately expandable, including when the service count is zero.

Loaded embedded forms use the existing field, required-state and privacy-information inspection.
A link does not imply an inspected destination form. An inspected current step does not imply that
later steps were inspected or that the processing satisfies GDPR.

The existing `bookingObservations` response field and storage type names are retained for API
compatibility. Their `Purpose` and `PurposeSource` fields now describe all supported external form
flows. The frontend treats a missing purpose in older booking-only responses as `Booking`, while
an explicit `Unknown` remains unknown.
