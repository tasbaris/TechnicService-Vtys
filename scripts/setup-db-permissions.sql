\set ON_ERROR_STOP on
-- Run as PostgreSQL administrator against the application database AFTER migrations.
-- Existing database/schema/table owner remains the separate migration owner.
-- Group roles have no passwords; create separate LOGIN members outside source control.
BEGIN;
SELECT 'CREATE ROLE technical_service_app NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT'
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname='technical_service_app') \gexec
SELECT 'CREATE ROLE technical_service_report NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT'
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname='technical_service_report') \gexec

REVOKE CREATE ON SCHEMA public FROM PUBLIC;
SELECT format('REVOKE CREATE, TEMPORARY ON DATABASE %I FROM PUBLIC', current_database()) \gexec
SELECT format('GRANT CONNECT ON DATABASE %I TO technical_service_app, technical_service_report', current_database()) \gexec
GRANT USAGE ON SCHEMA public TO technical_service_app, technical_service_report;
REVOKE ALL ON ALL TABLES IN SCHEMA public FROM technical_service_app, technical_service_report;
REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM technical_service_app, technical_service_report;
REVOKE EXECUTE ON ALL ROUTINES IN SCHEMA public FROM PUBLIC, technical_service_report;
-- PUBLIC table access would also apply to the restricted reporting login.
REVOKE ALL ON ALL TABLES IN SCHEMA public FROM PUBLIC;
REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM PUBLIC;

GRANT SELECT, INSERT, UPDATE, DELETE ON "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserTokens", "AspNetRoleClaims",
 "Customers", "Devices", "ServiceOrders", "OperationTypes", "ServiceOperations", "SpareParts", "PartUsages", "StockMovements", "ServiceStatusHistories" TO technical_service_app;
GRANT SELECT ON "__EFMigrationsHistory" TO technical_service_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO technical_service_app;
GRANT SELECT ON vw_open_services,vw_technician_workload,vw_low_stock_parts,vw_customer_service_history,vw_monthly_service_totals,vw_masked_customers TO technical_service_app,technical_service_report;
GRANT EXECUTE ON PROCEDURE sp_use_spare_part(integer,integer,integer,text), sp_complete_service(integer,text) TO technical_service_app;
GRANT EXECUTE ON FUNCTION fn_service_total(integer),fn_service_duration_hours(integer) TO technical_service_app;
-- Report views use this SECURITY DEFINER function without granting raw table access.
-- Its owner must be the migration owner, never an app/report login; search_path is fixed.
ALTER FUNCTION fn_service_total(integer) SECURITY DEFINER SET search_path = pg_catalog, public, pg_temp;
GRANT EXECUTE ON FUNCTION fn_service_total(integer) TO technical_service_report;
-- Prevent future routines from being executable through PUBLIC (run for each object owner).
SELECT format('ALTER DEFAULT PRIVILEGES FOR ROLE %I IN SCHEMA public REVOKE EXECUTE ON FUNCTIONS FROM PUBLIC',pg_get_userbyid(datdba))
FROM pg_database WHERE datname=current_database() \gexec
COMMIT;
