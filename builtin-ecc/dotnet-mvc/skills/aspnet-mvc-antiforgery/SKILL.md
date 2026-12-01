---
name: aspnet-mvc-antiforgery
description: ASP.NET Core MVC security workflow for enforcing ValidateAntiForgeryToken on state-changing endpoints, safe JSON fetch headers, and input validation.
---

# ASP.NET Core MVC Antiforgery & Input Validation

## Server-Side Enforcement
- Decorate every `POST`, `PUT`, `PATCH`, and `DELETE` controller action with `[ValidateAntiForgeryToken]`.
- Validate incoming ViewModels with DataAnnotations and check `ModelState.IsValid` before invoking any Service mutation.
- Never trust client-supplied IDs or flags without verifying existence and authorization in the Service layer.

## Fetch / AJAX Integration
For Razor forms and JavaScript `fetch` calls:
1. Render `@Html.AntiForgeryToken()` inside the view or form.
2. Read `document.querySelector('input[name="__RequestVerificationToken"]')?.value`.
3. Send the token in the `RequestVerificationToken` header (or form body) on every mutating `fetch` request.

## Razor XSS Prevention
- Use Razor `@Model.Property` encoding by default; avoid `@Html.Raw(...)` for untrusted user or external content.
- In client-side DOM updates, prefer `textContent` over `innerHTML`.
