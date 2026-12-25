import { type PortalPrompt, type PortalRead } from "./penta-portal-reads";
const object = (v: unknown): v is Record<string, unknown> => v !== null && typeof v === "object" && !Array.isArray(v);
const kinds: PortalRead[] = ["next-class", "due-work", "outstanding-fees"];
export const portalQuestionProtocol = "academy-portal-question.v1";
export function portalQuestionReadiness(v: unknown) {
  return object(v) && Object.keys(v).sort().join() === "modelConversation,protocol,readOnly" &&
    v.protocol === portalQuestionProtocol && v.modelConversation === true && v.readOnly === true;
}
export function portalQuestion(v: unknown, request: string, text: string, previous: PortalRead | null):
  { kind: "read" | "clarify" | "unavailable"; prompt: PortalPrompt | null; usePrevious: boolean } {
  const fail = () => Error("Unverified portal interpretation.");
  if (!object(v) || Object.keys(v).sort().join() !== "kind,learnerName,protocol,readKind,requestId,usePrevious" ||
      v.protocol !== portalQuestionProtocol || v.requestId !== request || !["read", "clarify", "unavailable"].includes(String(v.kind)) ||
      typeof v.usePrevious !== "boolean") throw fail();
  if (v.kind !== "read") {
    if (v.readKind !== null || v.learnerName !== null || v.usePrevious) throw fail();
    return { kind: v.kind as "clarify" | "unavailable", prompt: null, usePrevious: false };
  }
  if (!kinds.includes(v.readKind as PortalRead) || v.usePrevious && (!previous || v.learnerName !== null)) throw fail();
  const name = v.learnerName;
  if (!(name === null || typeof name === "string" && name.trim() && name.length <= 80 && !/[\u0000-\u001f\u007f-\u009f]/.test(name) &&
      !/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(name))) throw fail();
  if (typeof name === "string") {
    let pos = -1, valid = false;
    while ((pos = text.indexOf(name, pos + 1)) >= 0) {
      const word = (s: string | undefined) => s !== undefined && /[\p{L}\p{N}]/u.test(s);
      if ((!word(text[pos - 1]) || !word(name[0])) && (!word(text[pos + name.length]) || !word(name[name.length - 1]))) { valid = true; break; }
    }
    if (!valid) throw fail();
  }
  return { kind: "read", prompt: { kind: v.readKind as PortalRead, learnerName: name as string | null }, usePrevious: v.usePrevious };
}
