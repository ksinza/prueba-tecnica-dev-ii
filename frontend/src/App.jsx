import { AuthProvider } from './context/AuthContext';
import AppRoutes from './routes/AppRoutes';

// AuthProvider envuelve las rutas: cualquier página puede leer la sesión con useAuth().
export default function App() {
  return (
    <AuthProvider>
      <AppRoutes />
    </AuthProvider>
  );
}
