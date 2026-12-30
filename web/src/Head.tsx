// The title of a view. Copyright (c) 2026 Mohammed Aflah. MIT Licence.

export const Head = ({ title, children }: { title: string; children: React.ReactNode }) => (
  <header className="head">
    <h1>{title}</h1>
    <p>{children}</p>
  </header>
);
