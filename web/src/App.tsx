import { BrowserRouter, Route, Routes } from "react-router";
import { AppShell } from "@/app/AppShell";
import { AddPatronPage } from "@/pages/AddPatronPage";
import { AddTitlePage } from "@/pages/AddTitlePage";
import { EditPatronPage } from "@/pages/EditPatronPage";
import { EditTitlePage } from "@/pages/EditTitlePage";
import { FindPatronPage } from "@/pages/FindPatronPage";
import { HomePage } from "@/pages/HomePage";
import { PatronPage } from "@/pages/PatronPage";
import { PatronTypesPage } from "@/pages/PatronTypesPage";
import { NotFoundPage } from "@/pages/NotFoundPage";
import { ReturnBooksPage } from "@/pages/ReturnBooksPage";
import { TitlePage } from "@/pages/TitlePage";

/**
 * Each address and its screen. An address that no route names, such as the
 * old /members, shows "Page not found" (brief 015, part 2, step 5).
 */
export const pageRoutes = (
  <>
    <Route index element={<HomePage />} />
    <Route path="patrons" element={<FindPatronPage />} />
    <Route path="patrons/new" element={<AddPatronPage />} />
    <Route path="patrons/:id" element={<PatronPage />} />
    <Route path="patrons/:id/edit" element={<EditPatronPage />} />
    <Route path="returns" element={<ReturnBooksPage />} />
    <Route path="titles/new" element={<AddTitlePage />} />
    <Route path="titles/:id" element={<TitlePage />} />
    <Route path="titles/:id/edit" element={<EditTitlePage />} />
    <Route path="patron-types" element={<PatronTypesPage />} />
    <Route path="*" element={<NotFoundPage />} />
  </>
);

/** Maps each address to its screen in the app shell. React Router is used as a library (FE-001, FE-003). */
export function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<AppShell />}>{pageRoutes}</Route>
      </Routes>
    </BrowserRouter>
  );
}
