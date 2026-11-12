export default function FormObservations({ observations = [] }) {
  return (
    <section aria-labelledby="form-observations-heading">
      <h2 id="form-observations-heading">Form observations</h2>

      {observations.length === 0 ? (
        <p>No forms were observed.</p>
      ) : (
        <ul>
          {observations.map((form) => (
            <li key={form.id}>
              <strong>{form.name}</strong>
              {" — "}
              {form.action}
              {" — "}
              {form.method}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
