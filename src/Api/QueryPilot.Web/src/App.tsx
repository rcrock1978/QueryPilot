import { BrowserRouter, Route, Routes } from 'react-router-dom';
import { QueryComposer } from './features/queries/QueryComposer';
import { SavedQueryLibrary } from './features/savedQueries/SavedQueryLibrary';
import { AuditLogView } from './features/audit/AuditLogView';
import { AppLayout } from './components/AppLayout';

export function App(): JSX.Element {
  return (
    <BrowserRouter>
      <AppLayout>
        <Routes>
          <Route path="/" element={<QueryComposer />} />
          <Route path="/saved" element={<SavedQueryLibrary />} />
          <Route path="/audit" element={<AuditLogView />} />
        </Routes>
      </AppLayout>
    </BrowserRouter>
  );
}
