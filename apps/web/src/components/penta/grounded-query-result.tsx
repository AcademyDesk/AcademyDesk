"use client";
import Link from "next/link";
import type { QueryReceipt } from "@/lib/penta-query-conversation";

export default function GroundedQueryResult({ receipt, active, disabled, open }: {
  receipt: QueryReceipt; active: boolean; disabled: boolean; open: (position: number) => void;
}) {
  return <div aria-label="Verified academy result">{receipt.result && <><ol>{receipt.result.records.map((record, index) => <li key={record.id}>
            {receipt.result!.entity === "batch" || receipt.result!.entity === "session" || receipt.result!.entity === "attendance" ? <><strong>{record.label}</strong> · <Link href={record.sourcePath}>{receipt.result!.entity === "attendance" ? "Open Manual attendance" : receipt.result!.entity === "session" ? "Open Manual schedule" : "Open Manual batch directory"}</Link></> : <Link href={record.sourcePath}>{record.label}</Link>}{record.code && <> · {record.code}</>}
            {record.attendance && <div aria-label="Stored student attendance"><p><strong>{record.attendance.status}</strong> · {record.attendance.batch}</p><p>Mark updated <time dateTime={record.attendance.markedAtUtc}>{new Date(record.attendance.markedAtUtc).toLocaleString(undefined,{timeZone:receipt.result!.calendarScope!.timeZone})}</time></p></div>}
            {record.schedule && receipt.result!.calendarScope ? <div aria-label="Verified class time"><p><time dateTime={record.schedule.startUtc}>{new Date(record.schedule.startUtc).toLocaleString(undefined,{timeZone:receipt.result!.calendarScope.timeZone})}</time> – <time dateTime={record.schedule.endUtc}>{new Date(record.schedule.endUtc).toLocaleString(undefined,{timeZone:receipt.result!.calendarScope.timeZone})}</time></p><p>{receipt.result!.calendarScope.timeZone} · {record.schedule.deliveryMode} · {record.schedule.status}{record.schedule.teacher && <> · {record.schedule.teacher}</>}</p></div>
              : <p>{record.active ? "Active" : "Inactive"}{record.subjects.length > 0 && <> · {record.subjects.join(", ")}</>}</p>}
            {record.balances && (record.balances.length > 0 ? <ul aria-label="Exact outstanding balances">{record.balances.map(balance => <li key={balance.currency}>{balance.currency} {balance.outstandingExact}</li>)}</ul> : <p>No outstanding balances in this snapshot.</p>)}
            {active && <button className="pui-button pui-button-quiet" type="button" disabled={disabled}
              onClick={() => open(index + 1)}>Open result {index + 1} in conversation</button>}
          </li>)}</ol>{receipt.result.balanceScope && <p>{receipt.result.balanceScope}</p>}{receipt.result.attendanceScope && <p>{receipt.result.attendanceScope}</p>}<small>Source: {receipt.result.entity === "student-fees" ? "Invoices / Completed + Reconciled payments / Active enrollments" : `academy ${receipt.result.entity} records`} · Checked <time dateTime={receipt.result.asOfUtc}>{new Date(receipt.result.asOfUtc).toLocaleString()}</time></small></>}</div>;
}
