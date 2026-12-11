"use client";

import { createContext, useContext } from "react";
import type { QueryView } from "@/lib/penta-query-conversation";
import type { TaskView } from "@/lib/penta-task-conversation";

/** In-memory projection of already verified host receipts. No extra reads,
 * permissions, browser persistence or model selection are performed here. */
export type PentaWorkspaceSnapshot = Pick<QueryView, "available" | "pending" | "turns" | "entities" | "phase" | "hasMore">;
export const PentaWorkspaceContext = createContext<((view: PentaWorkspaceSnapshot | null) => void) | null>(null);
export const usePentaWorkspaceProjection = () => useContext(PentaWorkspaceContext);
export type PentaTaskWorkspaceSnapshot = Pick<TaskView, "available" | "busy" | "phase" | "turns" | "tasks" | "operations" | "notice">;
export const PentaTaskWorkspaceContext = createContext<((view: PentaTaskWorkspaceSnapshot | null) => void) | null>(null);
export const PentaTaskReviewContext = createContext<HTMLElement | null>(null);
export const usePentaTaskProjection = () => useContext(PentaTaskWorkspaceContext);
export const usePentaTaskReviewTarget = () => useContext(PentaTaskReviewContext);
