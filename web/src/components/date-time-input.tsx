"use client";

import { useState, type ComponentProps } from "react";

/**
 * A date or time box whose owner may keep something other than what is typed (a time outside the allowed range becomes
 * "none", a return date becomes a number of days). A plain controlled input would then be rewritten on every key, which
 * resets the browser's hour / minute / am-pm (or month / day / year) parts mid-typing. This one shows exactly what is
 * being typed while it has focus and only takes the owner's value back when focus leaves. The look of every date and
 * time box, here or not, comes from globals.css.
 */
export function DateTimeInput({ value, onChange, onBlur, ...rest }: Omit<ComponentProps<"input">, "type" | "value"> & { type: "date" | "time"; value: string }) {
  const [typing, setTyping] = useState<string | null>(null);
  return (
    <input
      {...rest}
      value={typing ?? value}
      onChange={(e) => {
        setTyping(e.target.value);
        onChange?.(e);
      }}
      onBlur={(e) => {
        setTyping(null);
        onBlur?.(e);
      }}
    />
  );
}
