---
name: sql-server
description: Use when writing SQL queries, stored procedures, tables, or Entity Framework migrations.
---
- Use parameterized queries. Never build SQL by joining strings with user input.
- Use Entity Framework migrations for schema changes. Never edit the database by hand.
- Name tables and columns the same way the existing database does.
- Before running destructive changes (DROP, DELETE without WHERE, removing columns), ask me first.
- Explain query plans or slow queries in plain language.
