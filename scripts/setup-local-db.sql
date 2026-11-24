\set ON_ERROR_STOP on
-- Yerel PostgreSQL yöneticisiyle çalıştırılır. Mevcut nesneler değiştirilmez.
-- Parola burada tutulmaz; psql içinde \password kullanılır.
SELECT 'CREATE ROLE technical_service_dev_owner LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE'
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'technical_service_dev_owner')
\gexec

SELECT 'CREATE DATABASE technical_service_dev OWNER technical_service_dev_owner'
WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'technical_service_dev')
\gexec

SELECT datname, pg_get_userbyid(datdba) AS owner
FROM pg_database WHERE datname = 'technical_service_dev';
