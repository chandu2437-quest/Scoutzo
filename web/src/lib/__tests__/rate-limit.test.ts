import { describe, expect, it } from "vitest";
import { botMayVisit, isBot, isProbe, visitLine } from "../rate-limit";

const chrome = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

describe("bots", () => {
  it("tells self-declared bots and scripts from browsers", () => {
    expect(isBot(chrome)).toBe(false);
    expect(isBot("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)")).toBe(true);
    expect(isBot("curl/8.7.1")).toBe(true);
    expect(isBot(null)).toBe(true);
  });

  it("lets bots load only what robots.txt allows, plus About and shared links", () => {
    for (const path of ["/", "/about", "/p/abc123", "/i/abc123"]) expect(botMayVisit(path)).toBe(true);
    for (const path of ["/title/42", "/movies", "/discover/tonight", "/restaurants", "/plans", "/pricing"]) expect(botMayVisit(path)).toBe(false);
  });
});

describe("scanner probes", () => {
  it("recognises addresses only scanners ask for", () => {
    for (const path of ["/.env", "/.env.local", "/.git/config", "/.DS_Store", "/wp-admin/setup-config.php", "/wp-login.php", "/info.php",
      "/phpinfo.php", "/actuator/env", "/_profiler/phpinfo", "/graphql", "/api", "/api/v1/users", "/config/database.yml", "/env",
      "/rails/info", "/upload", "/backup.zip", "/title/../.env"]) expect(isProbe(path), path).toBe(true);
  });

  it("never mistakes a real page, a shared link or a mistyped address for one", () => {
    for (const path of ["/", "/about", "/movies", "/title/0191-abc", "/discover/date-night", "/plans/new", "/p/token", "/i/token",
      "/experiences/quest-experience:picnic", "/place-photo", "/.well-known/security.txt", "/robots.txt", "/moveis", "/settings",
      "/plans/123/calendar", "/reset-password", "/new-and-leaving"]) expect(isProbe(path), path).toBe(false);
  });
});

describe("visit log line", () => {
  it("never holds ids, tokens, query strings or a person's user agent", () => {
    expect(visitLine("GET", "/title/0191-abc", chrome)).toBe("visit GET /title/* person");
    expect(visitLine("GET", "/p/secret-token", chrome)).toBe("visit GET /p/* person");
    expect(visitLine("GET", "/", chrome)).toBe("visit GET / person");
    expect(visitLine("POST", "/movies", chrome)).toBe("visit POST /movies person");
  });

  it("names a bot by the start of its user agent", () => {
    expect(visitLine("GET", "/title/1", "AhrefsBot/7.0")).toBe('visit GET /title/* bot "AhrefsBot/7.0"');
    expect(visitLine("GET", "/", null)).toBe('visit GET / bot ""');
  });
});
