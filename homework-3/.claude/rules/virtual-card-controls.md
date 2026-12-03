# Virtual card control rules

Apply these rules to work in the homework workspace.

- Follow the objective and requirement IDs in the submission spec. Preserve an ID when revising its wording. Name each task's objective and write its acceptance criterion as an observable result. [Feature specification](../../specification.md)
- Use `personal freeze` for the holder's choice and `issuer hold` for an external restriction. Reserve `Pending` for an accepted request with an unresolved result. Use explicit Freeze and Unfreeze actions.
- Evaluate examples in issuer order. Use a fresh authorization, an earlier approval presented for capture, and a sibling card when changing the purchase boundary.
- Check access before a lookup or replay. A staff example needs a role, assigned case, and purpose. Use synthetic opaque references and safe reason categories throughout.
- For a failure, state the visible outcome, whether the issuer could have acted, and the evidence needed to resolve it. A timeout alone cannot confirm or reverse a change.
- Keep proposed performance numbers labeled as assumptions and preserve their measurement windows. Keep planning and verification work for this assignment in Markdown. [Agent guidelines](../../agents.md)
