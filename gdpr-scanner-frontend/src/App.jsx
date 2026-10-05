import { useState } from "react";
import ScanPage from "./pages/ScanPage";

import "./App.css";

function App() {
  const [count, setCount] = useState(0);

  return (
    <>
      <section id="center">
        {/* Navbar to be developed */}
        <div className="main">
          <h1>Welcome to the GDPR Scanner</h1>
          <p>
            This is a tool for you to conduct a preliminary test of GDPR
            compliance for your website.
          </p>
          <p>
            Ensure your website is publicly accessible for the scan to work
            correctly.
          </p>
          <p>
            The scan results will help you identify potential GDPR compliance
            issues on your website.
          </p>
          <p>
            Note that this tool provides a preliminary assessment and may not
            cover all aspects of GDPR compliance.
          </p>
          <p>Note that no data will be saved between scans.</p>
          <p>
            Please enter the URL of your website below to push the button to
            begin the scan.
          </p>
          <ScanPage />
        </div>
      </section>
      {/* Closing the main section */}

      {/* <div className="ticks"></div> */}
      {/* <section id="spacer"></section> */}
    </>
  );
}

export default App;
