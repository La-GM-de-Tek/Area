import jsxA11y from "eslint-plugin-jsx-a11y-x";
import reactHooks from "eslint-plugin-react-hooks";
import tseslint from "typescript-eslint";

export default tseslint.config(
  { ignores: ["dist", "src/api/schema.d.ts"] },
  tseslint.configs.recommended,
  reactHooks.configs.flat.recommended,
  // Accessibilité de base vérifiée à chaque lint (CI_CD.md, P1). Fork eslint-community de
  // eslint-plugin-jsx-a11y, qui ne supporte pas encore ESLint 10.
  jsxA11y.configs.recommended,
);
