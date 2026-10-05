import ScanPage from "./pages/ScanPage";
import "./App.css";

function App() {
  return (
    <>
      <div className="app-splash">
        <section className="app-page-header">
          {/* Navbar/Header to be developed */}
        </section>
        <section className="app-page-main">
          <div className="app-page__import-scan-page">
            {/* Scan page component */}
            <ScanPage />
          </div>
        </section>
        <section className="app-page-footer">
          {/* Footer to be developed */}
        </section>
      </div>
    </>
  );
}

export default App;
