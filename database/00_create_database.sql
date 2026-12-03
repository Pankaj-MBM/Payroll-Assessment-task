-- Only needed for manual setup. The API creates the database itself in Development.
IF DB_ID(N'PayrollDb') IS NULL
    CREATE DATABASE PayrollDb;
GO
