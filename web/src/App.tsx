import {
  createBrowserRouter,
  createRoutesFromElements,
  Route,
  RouterProvider,
} from "react-router";
import { AppShell } from "@/app/AppShell";
import { AddPatronPage } from "@/pages/AddPatronPage";
import { AddTitlePage } from "@/pages/AddTitlePage";
import { BatchCoversPage } from "@/pages/BatchCoversPage";
import { CatalogueListsPage } from "@/pages/CatalogueListsPage";
import { EditTitlePage } from "@/pages/EditTitlePage";
import { HistoryPage } from "@/pages/HistoryPage";
import { HomePage } from "@/pages/HomePage";
import { MoneyPage } from "@/pages/MoneyPage";
import { PatronPage } from "@/pages/PatronPage";
import { PatronsPage } from "@/pages/PatronsPage";
import { PatronTypesPage } from "@/pages/PatronTypesPage";
import { NotFoundPage } from "@/pages/NotFoundPage";
import { ReadyForPickupPage } from "@/pages/ReadyForPickupPage";
import { ReturnBooksPage } from "@/pages/ReturnBooksPage";
import { TelegramPage } from "@/pages/TelegramPage";
import { TitlePage } from "@/pages/TitlePage";
import { TitlesPage } from "@/pages/TitlesPage";

/**
 * Each address and its screen. An address that no route names, such as the
 * old /members or /patrons/{id}/edit, shows "Page not found" (brief 015,
 * part 2, step 5, and brief 017, part 2, step 12).
 */
export const pageRoutes = (
  <>
    <Route index element={<HomePage />} />
    <Route path="patrons" element={<PatronsPage />} />
    <Route path="patrons/new" element={<AddPatronPage />} />
    <Route path="patrons/:id" element={<PatronPage />} />
    <Route path="telegram" element={<TelegramPage />} />
    <Route path="returns" element={<ReturnBooksPage />} />
    <Route path="ready-for-pickup" element={<ReadyForPickupPage />} />
    <Route path="history" element={<HistoryPage />} />
    <Route path="money" element={<MoneyPage />} />
    <Route path="titles" element={<TitlesPage />} />
    <Route path="titles/new" element={<AddTitlePage />} />
    <Route path="titles/:id" element={<TitlePage />} />
    <Route path="titles/:id/edit" element={<EditTitlePage />} />
    <Route path="batch-covers" element={<BatchCoversPage />} />
    <Route path="patron-types" element={<PatronTypesPage />} />
    <Route path="catalogue-lists" element={<CatalogueListsPage />} />
    <Route path="*" element={<NotFoundPage />} />
  </>
);

let router: ReturnType<typeof createBrowserRouter> | undefined;

/**
 * Maps each address to its screen in the app shell. React Router is used as
 * a library (FE-001, FE-003). It is a data router, because only a data router
 * lets a page ask before staff leave it (`LeaveGuard`). It is made on first
 * use, because it reads the browser's address.
 */
export function App() {
  router ??= createBrowserRouter(
    createRoutesFromElements(
      <Route element={<AppShell />}>{pageRoutes}</Route>,
    ),
  );
  return <RouterProvider router={router} />;
}
