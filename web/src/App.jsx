import React, { useCallback, useEffect, useState } from "react";

async function getJson(url) {
  const res = await fetch(url);
  if (!res.ok) throw new Error(`${url} returned ${res.status}`);
  return res.json();
}

export default function App() {
  const [specimens, setSpecimens] = useState([]);
  const [selected, setSelected] = useState(null);
  const [audit, setAudit] = useState(null);
  const [hl7, setHl7] = useState("");
  const [ack, setAck] = useState("");
  const [error, setError] = useState("");

  const refresh = useCallback(async () => {
    try {
      setSpecimens(await getJson("/api/specimens"));
      setError("");
    } catch (e) {
      setError(e.message);
    }
  }, []);

  useEffect(() => {
    refresh();
  }, [refresh]);

  async function open(barcode) {
    try {
      setSelected(await getJson(`/api/specimens/${barcode}`));
      setAudit(await getJson(`/api/specimens/${barcode}/audit`));
    } catch (e) {
      setError(e.message);
    }
  }

  async function submit() {
    try {
      const res = await fetch("/api/hl7", { method: "POST", body: hl7.replace(/\n/g, "\r") });
      setAck((await res.text()).replace(/\r/g, "\n"));
      await refresh();
      if (selected) await open(selected.barcode);
    } catch (e) {
      setError(e.message);
    }
  }

  return (
    <main>
      <h1>LabBridge</h1>
      {error && <p className="error">{error}</p>}

      <section>
        <h2>Send an HL7 v2 message (ORM^O01 or ORU^R01)</h2>
        <textarea rows={8} value={hl7} onChange={(e) => setHl7(e.target.value)} placeholder="MSH|^~\&|..." />
        <button onClick={submit} disabled={!hl7.trim()}>Send</button>
        {ack && <pre>{ack}</pre>}
      </section>

      <section>
        <h2>Specimens</h2>
        <table>
          <thead>
            <tr><th>Barcode</th><th>Patient</th><th>Test</th><th>Status</th></tr>
          </thead>
          <tbody>
            {specimens.map((s) => (
              <tr key={s.barcode} onClick={() => open(s.barcode)} className="row">
                <td>{s.barcode}</td>
                <td>{s.patientName}</td>
                <td>{s.testCode}</td>
                <td>{s.status}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>

      {selected && (
        <section>
          <h2>{selected.barcode}</h2>
          <ul>
            {selected.observations.map((o, i) => (
              <li key={i}>{o.name || o.code}: {o.value} {o.units} {o.flag && `(${o.flag})`}</li>
            ))}
          </ul>
          {audit && (
            <>
              <h3>Chain of custody {audit.chainIntact ? "(intact)" : `(BROKEN at entry ${audit.firstBrokenSeq})`}</h3>
              <ol>
                {audit.entries.map((e) => (
                  <li key={e.seq}>{e.timestampUtc} {e.action} by {e.actor}</li>
                ))}
              </ol>
            </>
          )}
        </section>
      )}
    </main>
  );
}
