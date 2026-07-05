import type { ReactNode } from 'react';
import { NavLink } from 'react-router-dom';
import clsx from 'clsx';
import styles from './AppLayout.module.css';

interface AppLayoutProps {
  children: ReactNode;
}

const navItems = [
  { to: '/', label: 'Ask' },
  { to: '/saved', label: 'Saved queries' },
  { to: '/audit', label: 'Audit log' },
] as const;

export function AppLayout({ children }: AppLayoutProps): JSX.Element {
  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <div className={styles.brand}>QueryPilot</div>
        <nav aria-label="Primary" className={styles.nav}>
          {navItems.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.to === '/'}
              className={({ isActive }) => clsx(styles.navLink, isActive && styles.active)}
            >
              {item.label}
            </NavLink>
          ))}
        </nav>
      </header>
      <main className={styles.main}>{children}</main>
    </div>
  );
}
