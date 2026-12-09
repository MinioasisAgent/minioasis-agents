import { BrowserRouter, Route, Routes } from "react-router";
import { AppShell } from "@/app/AppShell";
import { AddMemberPage } from "@/pages/AddMemberPage";
import { AddTitlePage } from "@/pages/AddTitlePage";
import { EditMemberPage } from "@/pages/EditMemberPage";
import { EditTitlePage } from "@/pages/EditTitlePage";
import { FindMemberPage } from "@/pages/FindMemberPage";
import { HomePage } from "@/pages/HomePage";
import { MemberPage } from "@/pages/MemberPage";
import { MemberTypesPage } from "@/pages/MemberTypesPage";
import { NotFoundPage } from "@/pages/NotFoundPage";
import { ReturnBooksPage } from "@/pages/ReturnBooksPage";
import { TitlePage } from "@/pages/TitlePage";

/** Maps each address to its screen. React Router is used as a library (FE-001, FE-003). */
export function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<AppShell />}>
          <Route index element={<HomePage />} />
          <Route path="members" element={<FindMemberPage />} />
          <Route path="members/new" element={<AddMemberPage />} />
          <Route path="members/:id" element={<MemberPage />} />
          <Route path="members/:id/edit" element={<EditMemberPage />} />
          <Route path="returns" element={<ReturnBooksPage />} />
          <Route path="titles/new" element={<AddTitlePage />} />
          <Route path="titles/:id" element={<TitlePage />} />
          <Route path="titles/:id/edit" element={<EditTitlePage />} />
          <Route path="member-types" element={<MemberTypesPage />} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}
